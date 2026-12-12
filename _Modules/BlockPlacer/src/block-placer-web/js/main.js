// The block placer: walk at eye level and place, clear or chisel blocks in a world made from a seed. Every action
// is also a call (window.placer and the host's messages), so she places, builds and learns as you do.
import * as THREE from './shared/three.module.min.js';
import { World, GROWS_ON, footTurn, FLOW_FILL, flowSection, CHUNK, AIR, BITS, SEA, SNOW, FLOOR, MATTER, materialId, materialName, withMaterial, materialsIn, materialsSaved, materialsDrop } from './world.js';
import { FACES, TURNS, turnCorner, lightOf, PER_ROW, SIDES, meshCells, farMesh, primaryColour } from './mesher.js';
import { buildBlocks } from './blocks.js';
import { KENNEY, TINT, ROCK_NAMES, GEM_NAMES, CAVE_NAMES } from './kenney.js';
import { Painter } from './shared/painter.js';
import { LooksDrawer } from './looksdrawer.js';
import { makeWindow, escHeld } from './shared/win.js';
import { QuickPick } from './quickpick.js';
import { GROW } from './grow.js';
import { lowestY, GROUND_SLACK, jointKindChecks, STOCK_BODY, makeBody, bodyPose, legDrop, makeCreature, CREATURES, figureChecks, makeAnimator, makeStill, STOCK_CLIPS, clipChecks, drives, samplePose, below, widestAxis, keepAbove, groundChecks, goneBy, KIND_RENAMED, kindNow } from './figure.js';
import { makeMaker } from './animate.js';
import { WEARABLES, wearGrid, wearPoints, wearFit, fitPose, FIT_POSES, wearIcon } from './wear.js';
import { makeWearing } from './wearing.js';
import { makeGrass, grassChecks } from './grass.js';
import { PART_ITEMS, partGrid, thickPicture, partChecks } from './parts.js';
import { makeBrain, newGraph, newId, NODES, setsOf, limbPattern, limbsOf, OTHER_PART, upgradeGraph, addUpgrade, CAPTURE_SECONDS, graphChecks, guardGraph, ovenGraph, panelGraph, consoleGraph, controllerGraph } from './graph.js';
import { pieceSpec, posedCells, zoneSpot, zoneCell, snapPose, compose, KITCHEN, itemGrid, itemIcon, ovenPiece, OVEN_CLIPS, OVEN_STATES, pieceChecks, ZONE_COLOURS, AHEAD, zoneName, curtainsPiece, CURTAIN_STATES, doorPiece, DOOR_CLIPS, panelPiece, gatePiece, GATE_CLIPS, GATE_STATES, consolePiece, CONSOLE_BUTTONS } from './pieces.js';
import { makeBlueprinting } from './blueprints/editor.js';
import { makeSpawner, FISH_TYPES, fishItem, habitatOf, siteOf, SPAWN, KINDS, DENS } from './spawning.js';
import { actionWord, zoneWords, actionClip, clipFits } from './actions.js';

const params = new URLSearchParams(location.search);
// A test run plays with a stand-in for the mouse being taken: the page acts as if it were, and the real cursor is left
// alone. Outside a test this is the browser's own pointer lock.
const lock = { held: null };
const lockedEl = () => params.has('checks') ? lock.held : document.pointerLockElement;
function lockLet() {
  if (!params.has('checks')) { document.exitPointerLock(); return; }
  if (lock.held) { lock.held = null; document.dispatchEvent(new Event('pointerlockchange')); }
}
window.lockLet = lockLet;
window.lockedEl = lockedEl;
// Esc lets go of it, as the browser lets go of a real one.
document.addEventListener('keydown', e => { if (params.has('checks') && e.key === 'Escape') lockLet(); }, true);
const blocks = buildBlocks();
// SkinMaker's seamless faces, 64 x 64, where there are some: <name>.png, or <name>_top/_side/_bottom.png. The rest keep
// the faces drawn here from a seed.
// A grey face given a block's colour: each pixel's grey times the colour over the face's mean grey, so the face
// averages to the colour and keeps its light and dark.
function tintFace(c, hex) {
  const g = c.getContext('2d'), d = g.getImageData(0, 0, c.width, c.height), px = d.data, n = parseInt(hex.slice(1), 16), col = [n >> 16 & 255, n >> 8 & 255, n & 255];
  let sum = 0, count = 0;
  for (let i = 0; i < px.length; i += 4) if (px[i + 3] > 100) { sum += px[i]; count++; }
  const mean = Math.max(1, sum / Math.max(1, count));
  for (let i = 0; i < px.length; i += 4) { const grey = px[i]; for (let k = 0; k < 3; k++) px[i + k] = Math.min(255, Math.round(grey * col[k] / mean)); }
  g.putImageData(d, 0, 0);
}
async function takeFaces() {
  // The one-file build carries its faces inside it (window.placerFaces); the page reads its textures folder.
  const inside = window.placerFaces;
  let files = inside ? Object.keys(inside) : [];
  if (!inside) try { files = await (await fetch('textures/index.json')).json(); } catch (e) { return; }
  const load = f => new Promise(ok => { const im = new Image(); im.onload = () => ok(im); im.onerror = () => ok(null); im.src = inside ? inside[f] : 'textures/' + f; });
  // One canvas a file within a block, so sides loading the same file share one atlas tile.
  for (const b of blocks.list) {
    if (!b.faces) continue;
    const made = new Map();
    b.faceFiles = {};
    const byFile = b.files || KENNEY[b.name];
    for (const part of ['top', 'side', 'bottom', 'front']) {
      if (part === 'front' && !(byFile && byFile.front)) continue;
      const own = files.includes(b.name + '_' + part + '.png') ? b.name + '_' + part + '.png' : files.includes(b.name + '.png') ? b.name + '.png' : null;
      const file = byFile && files.includes(byFile[part]) ? byFile[part] : own;
      if (!file) continue;
      if (!made.has(file)) {
        const im = await load(file); if (!im) continue;
        const c = document.createElement('canvas'); c.width = c.height = 64; c.getContext('2d').drawImage(im, 0, 0, 64, 64);
        if (b.tint || TINT[b.name]) tintFace(c, b.tint || TINT[b.name]);
        made.set(file, c);
      }
      b.faces[part] = made.get(file); b.faceFiles[part] = file;
    }
    b.icon = (b.faces.front || b.faces.side).toDataURL();
  }
}
await takeFaces();
let world = new World(Number(params.get('seed')) || 48213, blocks);
// Creatures in the world (spawning.js): zones rolled ahead of the player off one due list, made near, put away far,
// dens built from the world's own blocks (kept as the world's, not as built).
const spawnHost = {
  world: () => world, now: () => Date.now(),
  place(kind, x, z, heading, rec) {
    const id = placer.creature(kind, x, z, heading); if (id == null) return null;
    const c = creatureList.get(id); c.spawned = true;
    if (rec) { if (Number.isFinite(rec.hp) && rec.hp > 0) c.hp = rec.hp; if (rec.name) c.name = String(rec.name); if (rec.graph) c.graphName = String(rec.graph); }
    return id;
  },
  alive(id) { const c = creatureList.get(id); return !!c && !(c.rag && c.rag.dead); },
  at(id) { const c = creatureList.get(id); return c ? { x: c.walker.x, z: c.walker.z, heading: c.walker.heading } : null; },
  record(id) { const c = creatureList.get(id); return c ? { hp: c.hp != null ? c.hp : null, name: c.name || '', graph: c.graphName || '' } : null; },
  putAway(id) { const rec = this.record(id); placer.creatureGone(id); return rec; },
  ground: (x, z) => world.column(x, z).top,
  // A den's ground: away from the start, with no build or tree on it.
  free(x, z) {
    if (Math.hypot(x - 8, z - 8) < 96) return false;
    for (let dx = -6; dx <= 6; dx++) for (let dz = -6; dz <= 6; dz++) {
      const c = world.column(x + dx, z + dz); if (c.tree) return false;
      for (let dy = -1; dy <= 6; dy++) if (world.built.has((x + dx) + ',' + (c.top + dy) + ',' + (z + dz))) return false;
    }
    return true;
  },
  // Its blocks set and any plant on them taken away; the cells set come back, three numbers each.
  build(cells) {
    const own = new Set(cells.map(([x, y, z]) => x + ',' + y + ',' + z)), done = [], moved = [];
    for (const [x, y, z, name] of cells) {
      const b = blocks.byName[name]; if (!b) continue;
      if (world.set(x, y, z, b.id, 'world')) { world.built.delete(x + ',' + y + ',' + z); done.push(x, y, z); moved.push([x, y, z]); }
      const up = blocks.list[world.get(x, y + 1, z)];
      if (up && up.plant && !own.has(x + ',' + (y + 1) + ',' + z) && world.set(x, y + 1, z, AIR, 'world')) moved.push([x, y + 1, z]);
    }
    if (moved.length) remeshCells(moved);
    return done;
  },
  unbuilt(cells) { for (let i = 0; i + 2 < cells.length; i += 3) world.built.delete(cells[i] + ',' + cells[i + 1] + ',' + cells[i + 2]); }
};
const spawner = makeSpawner(spawnHost);

// The atlas: every face of every block in one picture, so a chunk is one mesh.
const TILE = 64;
// The atlas is 2048 x 2048: 1024 faces, room for every stock face and the ones painted after.
const atlas = document.createElement('canvas');
atlas.width = TILE * PER_ROW; atlas.height = TILE * PER_ROW;
const ag = atlas.getContext('2d');
ag.imageSmoothingEnabled = false;
const slot = {}, owned = {}, free = [];
let next = 0;
// Each side of a block has its slot: a stock block's four sides share one picture, a painted block's each have their own.
// A block laid again (saved over) draws into the tiles it had; those it no longer needs go to the next block.
const SIDE_OF = { top: 'top', under: 'bottom', right: 'side', left: 'side', front: 'side', back: 'side' };
function lay(b) {
  const seen = new Map(), had = owned[b.id] || [];
  for (const side of Object.keys(SIDE_OF)) {
    const pic = b.faces[side] || b.faces[SIDE_OF[side]];
    if (!seen.has(pic)) { const i = had.length ? had.shift() : free.length ? free.pop() : next++; ag.clearRect((i % PER_ROW) * TILE, Math.floor(i / PER_ROW) * TILE, TILE, TILE); ag.drawImage(pic, (i % PER_ROW) * TILE, Math.floor(i / PER_ROW) * TILE, TILE, TILE); seen.set(pic, i); }
    slot[b.id + side] = seen.get(pic);
  }
  free.push(...had); owned[b.id] = [...new Set(seen.values())];
}
// Tiles in use and the atlas's room, for the self-test and checks.
const atlasUse = () => ({ used: next - free.length, size: PER_ROW * PER_ROW });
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
  facing: (x, y, z, b) => world.facingAt(x, y, z, b),
  get info() { return blocks.list; },
  tile: tileOf,
  get water() { return blocks.byName.water ? blocks.byName.water.id : 0; },
  get markers() { return markersOn(); },
  autumn: id => leafTones(blocks.list[id]),
  placed: (x, y, z, id) => seedWorld().get(x, y, z) !== id,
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
  const info = blocks.list.map(b => ({ liquid: !!b.liquid, alpha: !!b.alpha, cutout: !!b.cutout, plant: !!b.plant, flat: !!b.flat, marker: !!b.marker, wet: !!b.wet, floats: !!b.floats, autumn: leafTones(b) }));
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
  return { k, cells: cells ? cells.slice() : new Uint16Array(CHUNK * CHUNK * CHUNK), facing };
}
function chunkPut(k) { if (chunker) chunker.postMessage(Object.assign({ kind: 'put' }, chunkPiece(k))); }
// Far ground of changed columns: each cell of bits by its primary colour, the changed columns with the top of their
// highest changed piece or bits, and a world as the seed made it to tell built cells from its own.
const farBits = new Map();
let farSeed = null;
function seedWorld() {
  if (!farSeed || farSeed.seed !== world.seed || farSeed.flat !== world.flat) farSeed = new World(world.seed, blocks, { flat: world.flat });
  return farSeed;
}
// Leaves placed by hand (767): an autumn mix of red, orange and brown, as tints of the leaves' own picture.
const AUTUMN = [[0.62, 0.17, 0.1], [0.8, 0.4, 0.12], [0.44, 0.27, 0.14]];
function leafTones(b) {
  if (!b || !b.name.startsWith('leaves') || !b.faces || !b.faces.top || !b.faces.top.getContext) return null;
  if (b.autumnOf === b.faces.top) return b.autumn;
  // Worked in linear light, as the drawing multiplies the picture by them.
  const lin = v => Math.pow(v, 2.2), px = b.faces.top.getContext('2d').getImageData(0, 0, b.faces.top.width, b.faces.top.height).data, sum = [0, 0, 0];
  let n = 0;
  for (let i = 0; i < px.length; i += 4) if (px[i + 3] > 100) { for (let k = 0; k < 3; k++) sum[k] += lin(px[i + k] / 255); n++; }
  const mean = sum.map(v => Math.max(0.004, v / Math.max(1, n)));
  b.autumnOf = b.faces.top; b.autumn = AUTUMN.map(t => t.map((v, k) => Math.min(40, lin(v) / mean[k])));
  return b.autumn;
}
function farBuilt() {
  const cols = new Map(), raise = (x, y, z) => { const k = Math.floor(x / CHUNK) + ',' + Math.floor(z / CHUNK), was = cols.get(k); if (was === undefined || y > was) cols.set(k, y); };
  for (const k of world.changedChunks) { const [cx, cy, cz] = k.split(',').map(Number); raise(cx * CHUNK, cy * CHUNK + CHUNK - 1, cz * CHUNK); }
  for (const cell of farBits.keys()) { const [x, y, z] = cell.split(',').map(Number); raise(x, y, z); }
  return { cols, seed: seedWorld(), bit: (x, y, z) => (farBits.size ? farBits.get(x + ',' + y + ',' + z) : undefined) };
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
const bitMat = new THREE.MeshLambertMaterial({ vertexColors: true }), flatBitMat = new THREE.MeshBasicMaterial({ vertexColors: true });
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
  const grid = new Uint32Array(BITS * BITS * BITS), E = BITS - 1, mat = materialId(b.name);
  for (let y = 0; y < BITS; y++) for (let z = 0; z < BITS; z++) for (let x = 0; x < BITS; x++) {
    const near = [[E - y, 'top', x, z], [y, 'under', x, E - z], [E - x, 'right', E - z, E - y], [x, 'left', z, E - y], [E - z, 'front', x, E - y], [z, 'back', E - x, E - y]];
    let n = near[0]; for (const m of near) if (m[0] < n[0]) n = m;
    const { d, w } = px[n[1]], i = (Math.floor((n[3] + 0.5) * w / BITS) * w + Math.floor((n[2] + 0.5) * w / BITS)) * 4;
    if (d[i + 3] < 128) continue;
    grid[bitAt(x, y, z)] = withMaterial(d[i] << 16 | d[i + 1] << 8 | d[i + 2], mat);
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
const player = { pos: new THREE.Vector3(), vel: new THREE.Vector3(), yaw: 0, pitch: 0, ground: false, crouch: false };
Object.assign(player.pos, world.spawn(8, 8));
const keys = new Set();
// Each block placer key by what it does: as Keybinds in the Tab menu's Settings set it, kept between visits, else its
// default.
const KEY_DEFAULTS = { forward: 'KeyW', back: 'KeyS', left: 'KeyA', right: 'KeyD', jump: 'Space', run: 'ShiftLeft', crouch: 'ControlLeft',
  mode: 'KeyQ', turning: 'KeyR', undo: 'KeyZ', redo: 'KeyC', editHere: 'KeyF', upMore: 'PageDown', upLess: 'Delete', acrossMore: 'Home',
  acrossLess: 'End', alongMore: 'Insert', alongLess: 'PageUp', hand: 'Digit0', slot1: 'Digit1', slot2: 'Digit2', slot3: 'Digit3', slot4: 'Digit4',
  slot5: 'Digit5', slot6: 'Digit6', slot7: 'Digit7', slot8: 'Digit8', slot9: 'Digit9', inventory: 'KeyE', blocks: 'Tab', blueprints: 'KeyB' };
const binds = Object.assign({}, KEY_DEFAULTS, (() => { try { return JSON.parse(localStorage.getItem('placer.keys') || '{}') || {}; } catch (e) { return {}; } })());
const keyIs = (e, what) => e.code === binds[what];
// A key as it is written on a keycap: Q, 1, Left Shift, Page Down.
const keyLabel = code => String(code || '').replace(/^Key|^Digit/, '').replace(/^(Shift|Control|Alt)(Left|Right)$/, (m, k, s) => s + ' ' + (k === 'Control' ? 'Ctrl' : k)).replace(/([a-z])([A-Z])/g, '$1 $2');
// The movement keys held, by the names a body's step reads (KeyW is forward, whichever key that is bound to).
const MOVES = ['forward', 'back', 'left', 'right', 'jump', 'run'];
const heldMoves = () => new Set(MOVES.filter(m => keys.has(binds[m])).map(m => KEY_DEFAULTS[m]));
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
const wet = (x, y, z) => { const b = world.get(Math.floor(x), Math.floor(y), Math.floor(z)); return b !== AIR && !!(blocks.list[b].liquid || blocks.list[b].wet) && y - Math.floor(y) < 0.88; };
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
  // Crouched (Left Ctrl turns it on and off, never held, since a browser's Ctrl+W closes the tab): slow, never off an
  // edge, eyes lower.
  const crouching = player.crouch, y0 = player.pos.y;
  const held = heldMoves(); if (crouching) held.add('Crouch');
  stepBody(player, held, dt, fishing.phase !== 'fight');
  lifeFall(y0);
  const p = player.pos, eye = player.eye || 1.6;
  player.eye = eye + ((crouching ? 1.3 : 1.6) - eye) * Math.min(1, dt * 12);
  camera.position.set(p.x, p.y + player.eye, p.z);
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
// The colour bits tool: a bar slot that places single bits of one solid colour on and against normal blocks; Shift+right click changes its colour.
const TOOL = -1;
bars[0][8] = TOOL;
// The empty hand: a tenth slot at the side of every bar. Holding it, nothing is placed and nothing shows where you look.
const HAND = 9, EMPTY = -1000;
// Q's modes; bits are placed with the colour bits tool, not a mode.
const MODES = ['block', 'flat', 'down'];
// Creative: a switch at the foot of the Tab window's side column, and what it allows under it: undo and redo, zoop (a
// dragged rectangle) and the fills. Survival reads the same key. Off, one block a press and Q has Block alone.
const creative = Object.assign({ undo: true, zoop: false, fills: true }, (() => { try { return JSON.parse(localStorage.getItem('placer.creativeParts') || '{}') || {}; } catch (e) { return {}; } })());
const isCreative = () => { try { return localStorage.getItem('placer.creative') === '1'; } catch (e) { return false; } };
const allows = part => isCreative() && !!creative[part];
const wandInHand = () => { const id = heldId(); return id >= ITEM && !!itemOf(id) && itemOf(id).name === 'wand'; };
// The fills step on Q only with the wand in hand and Fills allowed; the block they lay is the wand's.
const fillsNow = () => wandInHand() && allows('fills');
const fillBlock = () => (fillsNow() && (state.mode === 'flat' || state.mode === 'down') && blocks.list[state.wand] ? state.wand : null);
// How loot comes, each A or B and switched with placer.picks: parts by matter (B) or the block back (A); lying where it
// broke (A) or straight into the bag (B).
const picksDefaults = { loot: 'B', lands: 'A' };
const picks = Object.assign({}, picksDefaults, (() => { try { return JSON.parse(localStorage.getItem('placer.picks') || '{}') || {}; } catch (e) { return {}; } })());
for (const k of Object.keys(picksDefaults)) if (picks[k] !== 'A' && picks[k] !== 'B') picks[k] = picksDefaults[k];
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
function heldId() { return state.slot === HAND ? (state.handItem != null ? state.handItem : EMPTY) : bars[state.bar][state.slot]; }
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
for (const k of Object.keys(KITCHEN)) items.push({ name: k, label: KITCHEN[k].label, folder: 'Tools', kitchen: true, icon: itemIcon(k) });
// Foods: held in the hand from the bag to be eaten, not picked from Tab.
for (const [name, label] of [['fish', 'Fish'], ['fish_cooked', 'Cooked fish']]) items.push({ name, label, folder: 'Food', food: true, icon: picUrl('kenney/items/' + name + '.png') });
for (const type of Object.keys(FISH_TYPES)) items.push({ name: fishItem(type), label: FISH_TYPES[type].label, folder: 'Food', food: true, icon: fishIcon(type) });
// The Editor (Medium 14, _Check/1971): programs pieces, names them and connects them.
const EDITOR = ITEM + items.length;
items.push({ name: 'editor', label: 'Editor', folder: 'Tools', icon: editorIcon() });
const itemOf = id => id >= ITEM ? items[id - ITEM] : null;
// Its picture (1971): a teal slate, a dark screen with a red and a blue bar joined by a white stroke, a gold dial on
// a short stalk, two dark keys; 64 px.
function editorIcon() {
  const c = document.createElement('canvas'); c.width = c.height = 64; const g = c.getContext('2d');
  const box = (x, y, w, h, col, r) => { g.fillStyle = col; g.beginPath(); g.roundRect(x, y, w, h, r); g.fill(); };
  const dot = (x, y, r, col) => { g.fillStyle = col; g.beginPath(); g.arc(x, y, r, 0, Math.PI * 2); g.fill(); };
  box(46, 7, 3, 14, '#6b6157', 1); dot(47.5, 7, 4, '#e8b53a');
  box(3, 18, 58, 38, '#2f8a96', 7); box(3, 48, 58, 8, '#27717b', [0, 0, 7, 7]);
  for (const x of [13, 19, 25]) box(x, 51, 4, 2, '#1d5560', 1);
  box(8, 22, 31, 23, '#1b1d22', 4); box(11, 26, 11, 4, '#c9373a', 1); box(25, 35, 11, 4, '#3d7cc9', 1);
  g.strokeStyle = '#f2efe9'; g.lineWidth = 2; g.beginPath(); g.moveTo(20, 30); g.lineTo(27, 38); g.stroke();
  dot(50, 29, 7.5, '#e8b53a'); g.strokeStyle = '#7a5a12'; g.lineWidth = 2; g.beginPath(); g.moveTo(50, 29); g.lineTo(50, 23); g.stroke();
  box(41, 40, 8, 5, '#1b1d22', 2); box(51, 40, 8, 5, '#1b1d22', 2);
  return c.toDataURL('image/png');
}
const catches = { fish: { label: 'Fish', icon: picUrl('kenney/items/fish.png') }, fish_cooked: { label: 'Cooked fish', icon: picUrl('kenney/items/fish_cooked.png') }, bark: { label: 'Bark', icon: barkIcon() } };
for (const type of Object.keys(FISH_TYPES)) catches[fishItem(type)] = { label: FISH_TYPES[type].label, icon: fishIcon(type) };
// A fish's picture by its type: its body and belly colours and its marks (spots, stripes, bands, a lure, whiskers); 64 px.
function fishIcon(type) {
  fishIcon.made = fishIcon.made || new Map(); if (fishIcon.made.has(type)) return fishIcon.made.get(type);
  const f = FISH_TYPES[type], c = document.createElement('canvas'); c.width = c.height = 64; const g = c.getContext('2d');
  const body = () => { g.beginPath(); g.ellipse(29, 32, 22, 12, 0, 0, Math.PI * 2); };
  g.fillStyle = f.body; g.beginPath(); g.moveTo(46, 32); g.lineTo(62, 19); g.lineTo(58, 32); g.lineTo(62, 45); g.closePath(); g.fill();
  g.beginPath(); g.moveTo(22, 21); g.lineTo(36, 14); g.lineTo(40, 22); g.closePath(); g.fill();
  body(); g.fill(); g.save(); body(); g.clip();
  g.fillStyle = f.belly; g.beginPath(); g.ellipse(29, 40, 22, 8, 0, 0, Math.PI * 2); g.fill();
  g.fillStyle = g.strokeStyle = 'rgba(20, 20, 20, 0.35)';
  if (f.mark === 'spots') for (const [x, y] of [[24, 26], [32, 24], [38, 29], [28, 31], [42, 25], [20, 30]]) { g.beginPath(); g.arc(x, y, 1.8, 0, Math.PI * 2); g.fill(); }
  if (f.mark === 'stripes') { g.lineWidth = 2; for (let x = 18; x < 48; x += 6) { g.beginPath(); g.moveTo(x, 20); g.lineTo(x + 4, 30); g.stroke(); } }
  if (f.mark === 'bands') for (const x of [17, 29, 41]) { g.fillStyle = '#1b1b1b'; g.fillRect(x - 3, 16, 7, 34); g.fillStyle = '#f8f6f0'; g.fillRect(x - 2, 16, 5, 34); }
  g.restore(); g.strokeStyle = 'rgba(0, 0, 0, 0.5)'; g.lineWidth = 1.5; body(); g.stroke();
  if (f.mark === 'lure') { g.strokeStyle = f.belly; g.lineWidth = 1.5; g.beginPath(); g.moveTo(14, 22); g.quadraticCurveTo(10, 8, 4, 12); g.stroke(); g.fillStyle = '#f4e870'; g.beginPath(); g.arc(4, 13, 3, 0, Math.PI * 2); g.fill(); }
  if (f.mark === 'whiskers') { g.strokeStyle = '#2a2420'; g.lineWidth = 1.2; for (const d of [-4, 0, 4]) { g.beginPath(); g.moveTo(8, 34); g.lineTo(1, 36 + d); g.stroke(); } }
  g.fillStyle = '#f8f8f8'; g.beginPath(); g.arc(15, 29, 3.2, 0, Math.PI * 2); g.fill(); g.fillStyle = '#111'; g.beginPath(); g.arc(14.4, 29, 1.7, 0, Math.PI * 2); g.fill();
  const url = c.toDataURL('image/png'); fishIcon.made.set(type, url); return url;
}
// Bark as it comes off a log, drawn here: strips of the log's own browns.
function barkIcon() {
  const c = document.createElement('canvas'); c.width = c.height = 16; const g = c.getContext('2d'), tones = ['#5a3e22', '#6b4a2a', '#4a321b'];
  for (let x = 3; x < 13; x++) for (let y = 2; y < 14; y++) { g.fillStyle = tones[(x * 7 + (y >> 2) * 3) % 3]; g.fillRect(x + (y > 7 ? 1 : 0), y, 1, 1); }
  return c.toDataURL();
}
// What a bag entry shows: a catch or a drop by its own picture, a block by its face.
const bagLook = name => catches[name] || (blocks.byName[name] ? { label: blocks.byName[name].label || name, icon: blocks.byName[name].icon } : { label: name, icon: '' });
// The item menu's state: the piece it is open on, its side's tab and search, an item being dragged.
const itemMenu = { id: null, tab: 'bag', q: '', drag: null, root: null };
const bag = [];
// Jointed pieces set down, by id, and which piece each cell is part of (filled in with the pieces below).
const pieceList = new Map(), pieceAt = new Map();
// Entities (chapter 60): the next refID and the piece a connection waits on; kinds read from piece names.
const ENTITY_KINDS = [[/oven|stove|pot|grill/i, 'Cooking']];
const entities = { next: 1, from: null };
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
  document.querySelector('#mode b:not(.rk)').textContent = keyLabel(binds.mode); document.querySelector('#mode .rk').textContent = keyLabel(binds.turning);
  if (state.slot !== HAND) state.last = state.slot;
  markersChanged();
  bars[state.bar].forEach((id, i) => {
    const d = document.createElement('div'); d.className = i === state.slot ? 'on' : '';
    slotLook(d, id);
    d.innerHTML = '<span>' + escHtml(keyLabel(binds['slot' + (i + 1)])) + '</span>' + (id === TOOL ? '<i class="bitglyph"></i>' : ''); dropOn(d, state.bar, i); big.appendChild(d);
  });
  const hand = document.createElement('div'); hand.className = 'hand' + (state.slot === HAND ? ' on' : '');
  hand.innerHTML = '<span>' + escHtml(keyLabel(binds.hand)) + '</span><svg width="22" height="24" viewBox="0 0 22 24"><path d="M6 13V5.5a1.5 1.5 0 0 1 3 0V11M9 11V3.5a1.5 1.5 0 0 1 3 0V11M12 11V4.5a1.5 1.5 0 0 1 3 0V12M15 12V7.5a1.5 1.5 0 0 1 3 0V15c0 4-3 7-7 7s-6-2-7.5-5L2 13.5a1.4 1.4 0 0 1 2.3-1.6L6 14" fill="none" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round"/></svg>';
  if (state.handItem != null) { hand.innerHTML = '<span>' + escHtml(keyLabel(binds.hand)) + '</span>'; hand.style.backgroundImage = 'url(' + itemOf(state.handItem).icon + ')'; hand.classList.add('item'); }
  big.appendChild(hand);
  for (const [el, b] of [['barUp', (state.bar + 8) % 9], ['barDown', (state.bar + 1) % 9]]) {
    const row = document.getElementById(el); row.innerHTML = '';
    bars[b].forEach((id, n) => { const i = document.createElement('i'); slotLook(i, id); dropOn(i, b, n); row.appendChild(i); });
  }
  const dots = document.getElementById('barDots'); dots.innerHTML = '';
  for (let i = 0; i < 9; i++) { const d = document.createElement('i'); if (i === state.bar) d.className = 'on'; dots.appendChild(d); }
  if (!fillsNow()) state.mode = 'block';
  for (const s of document.querySelectorAll('#mode span[data-mode]')) { s.className = s.dataset.mode === state.mode ? 'on' : ''; s.hidden = s.dataset.mode !== 'block' && !fillsNow(); }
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
    // A wet plant goes only into water, a floating one only on it.
    if (b.wet && world.get(x, y, z) !== waterId() || b.floats && world.get(x, y - 1, z) !== waterId()) return false;
    if (!setBlock(x, y, z, b, by)) return false;
    // Grass under a placed block turns to dirt (the owner); a plant, a marker or water on it leaves it grass.
    if (world.get(x, y - 1, z) === blocks.byName.grass.id && !b.plant && !b.marker && !b.liquid) world.set(x, y - 1, z, blocks.byName.dirt.id, by);
    remesh(x, y, z); remesh(x, y - 1, z); worldTouched('place', x, y, z); tell({ did: 'place', x, y, z, block: name, by: by || 'you' }); return true;
  }); },
  // The whole cell, a block or a block cut into bits, in one go.
  clear(x, y, z, by) { if (by !== 'piece' && pieceBreak(x, y, z, by)) return true; return record([[x, y, z]], () => {
    if (world.get(x, y, z) === AIR && !world.bits.has(x + ',' + y + ',' + z)) return false;
    // A wet plant taken leaves its water.
    const wasWet = !!blocks.list[world.get(x, y, z)].wet;
    world.fill(x, y, z, null, by); if (wasWet) world.set(x, y, z, waterId(), by); meshBits(x + ',' + y + ',' + z); remesh(x, y, z); worldTouched('break', x, y, z); if (!by || by === 'you') lifeWork(LIFE.breakCost); tell({ did: 'clear', x, y, z, by: by || 'you' }); return true;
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
      if (world.get(Math.floor(p.x) + dx, Math.floor(p.y) + dy, Math.floor(p.z) + dz) === water) { near = [Math.floor(p.x) + dx, Math.floor(p.z) + dz]; break; }
    if (!near) return { water: false, caught: null };
    const got = Math.random() < 0.6 ? spawner.fishFrom(near[0] + 0.5, near[1] + 0.5) : null, caught = got === null ? null : got ? fishItem(got) : 'fish';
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
  mode(m) { state.mode = MODES.includes(m) && (m === 'block' || fillsNow()) ? m : 'block'; drawBars(); return state.mode; },
  // Creative and what it allows: a part set when on is given ('on', 'undo', 'zoop', 'fills'); all four come back.
  creative(part, on) { if (on !== undefined) setCreative(part, on); return { on: isCreative(), undo: creative.undo, zoop: creative.zoop, fills: creative.fills }; },
  // How heavy drawing is: the last frame's triangles and draw calls, pieces near and far, asks waiting, whether the
  // worker is on and how many pieces it made.
  drawn() {
    return { triangles: renderer.info.render.triangles, calls: renderer.info.render.calls, near: meshes.size, far: farMeshes.size,
      waiting: chunkAsks.size + farAsks.size, worker: !!chunker && chunking.worker, made: chunking.made, merge: chunking.merge };
  },
  // A far column as drawn: its step, its highest top and that top's colour, or null while it isn't drawn.
  farAt(cx, cz) { const m = farMeshes.get(cx + ',' + cz); return m ? farTopOf(m.geometry.attributes.position.array, m.geometry.attributes.normal.array, m.geometry.attributes.color.array, m.userData.step) : null; },
  // Breaking's settings as they stand, changed by any given (healAfter, healTime, left, hands, regrow, pickReach) and kept.
  breaking(set) {
    if (set && typeof set === 'object') {
      for (const k of Object.keys(breakDefaults)) if (k in set && typeof set[k] === typeof breakDefaults[k]) breaking[k] = set[k];
      if (!['becomes', 'keeps'].includes(breaking.left)) breaking.left = breakDefaults.left;
      if (!['slow', 'floor', 'kind'].includes(breaking.hands)) breaking.hands = breakDefaults.hands;
      try { localStorage.setItem('placer.breaking', JSON.stringify(breaking)); } catch (e) {}
    }
    return Object.assign({}, breaking);
  },
  // How loot comes as it stands (loot, lands, each A or B), changed by any given and kept.
  picks(set) {
    if (set && typeof set === 'object') {
      for (const k of Object.keys(picksDefaults)) if (set[k] === 'A' || set[k] === 'B') picks[k] = set[k];
      try { localStorage.setItem('placer.picks', JSON.stringify(picks)); } catch (e) {}
      drawBars();
    }
    return Object.assign({}, picks);
  },
  // Grass that can spread: how many cells, how many waiting, the last step's work.
  grass() { return { cells: grass.size(), waiting: grass.waiting(), work: grass.work() }; },
  // A part item shown for a picture: laid as bits a few blocks ahead, one lying beside it, the player standing back;
  // its picture given back. Null takes what was shown away.
  partShow(name, view) {
    for (const [cell, l] of partShown.splice(0)) { placer.clear(...cell, 'test'); if (l) lyingGone(l); }
    for (const l of lying) l.mesh.visible = true;
    const part = name && partOf(String(name)); if (!part) return null;
    if (view === 'side') return partSide(String(name), part);
    // A flat stone pad level with the player's feet, cleared above, so the ground's shape never hides it.
    const sx = Math.floor(player.pos.x), z = Math.floor(player.pos.z), y = world.spawn(sx, z).y, x = sx + 2;
    for (let dx = 1; dx <= 3; dx++) for (let dz = -1; dz <= 2; dz++) {
      for (let dy = 0; dy <= 2; dy++) placer.clear(sx + dx, y + dy, z + dz, 'test');
      if (world.get(sx + dx, y - 1, z + dz) !== blocks.byName.stone.id) { placer.clear(sx + dx, y - 1, z + dz, 'test'); placer.place(sx + dx, y - 1, z + dz, 'stone', 'test'); }
    }
    placer.fill(x, y, z, Array.from(part.grid), 'test');
    layLoot(String(name), 'test', [x, y, z + 1]);
    partShown.push([[x, y, z], lying[lying.length - 1]]);
    // Other loot hidden, so its counts stay out of the picture.
    for (const o of lying) if (o !== partShown[0][1]) o.mesh.visible = false;
    // Set straight on the pad's west side looking east and down: the later stand finds dry ground and keeps no turn.
    Object.assign(player.pos, { x: sx + 0.5, y, z: z + 0.5 }); player.vel.set(0, 0, 0); player.yaw = -Math.PI / 2; player.pitch = -35 * Math.PI / 180;
    return part.icon;
  },
  // Placed and dropped side by side, seen from the side; other loot hidden so its counts stay out.
  partSideAt() { const p = partShown[0]; return p ? { placed: p[0], dropped: p[1] && [p[1].pos.x, p[1].pos.y, p[1].pos.z] } : null; },
  // A part's picture rendered again from its bits, as after its bits change.
  // The shown part's drop held at one turn (radians) for a picture; none, spinning again.
  partSpin(a) { const l = partShown.length && partShown[0][1]; if (!l) return false; if (Number.isFinite(a)) l.spinAt = a; else delete l.spinAt; return true; },
  partRender(name) { partsMade.delete(String(name)); const part = partOf(String(name)); return part ? part.icon : null; },
  // A block's hardness by name, as breaking reads it.
  hardness(name) { return hardnessOf(String(name)); },
  // Loot lying in the world: its kind, its count and where.
  lying() { return lying.map(l => ({ item: l.item, n: l.n, x: l.pos.x, y: l.pos.y, z: l.pos.z })); },
  // A cell's wear: its block, the kind its break began as, its stage of how many, how much of the stage is left (0 to
  // 1), and the seconds a whole break takes with its own tool and by hand; null with nothing there to break.
  health(x, y, z) {
    const id = world.get(x, y, z), b = blocks.list[id], r = wear.get(x + ',' + y + ',' + z), st = r && r.now === id ? r : b && id !== AIR ? stageOf(b) : null;
    if (!st) return null;
    const i = st.i, floor = st.chain.stages[i][1], end = i + 1 < st.chain.stages.length ? st.chain.stages[i + 1][1] : 1, done = r && r.now === id ? r.done : floor;
    return { block: b.name, first: r && r.now === id ? r.first : b.name, stage: i, stages: st.chain.stages.length, left: Math.max(0, Math.min(1, (end - done) / (end - floor))), seconds: toolSeconds(st.chain, st.chain.tool), hand: handSeconds(st.chain), tool: st.chain.tool };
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
  // The nearest tree the seed grew with its whole trunk standing, within reach: its column, its ground's top and its
  // height; null with none.
  tree(reach) {
    if (world.flat) return null;
    const px = Math.floor(player.pos.x), pz = Math.floor(player.pos.z), r = Math.max(1, Math.min(96, Math.round(Number(reach) || 32)));
    let best = null, near = Infinity;
    for (let x = px - r; x <= px + r; x++) for (let z = pz - r; z <= pz + r; z++) {
      const col = world.column(x, z), d = (x - px) * (x - px) + (z - pz) * (z - pz);
      if (!col.tree || col.tree.shape === 'bush' || d >= near) continue;
      let whole = true;
      for (let y = col.top + 1; y <= col.top + col.tree.tall; y++) if (world.get(x, y, z) !== world.id(col.tree.trunk)) whole = false;
      if (whole) { best = { x, z, top: col.top, tall: col.tree.tall, trunk: col.tree.trunk }; near = d; }
    }
    return best;
  },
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
  // Her panels on screen (the map, the bars, the key rows, open windows), in screen pixels from the page's corner, so
  // eyes reading the world can leave them out. Read-only.
  panelBoxes() {
    const dpr = window.devicePixelRatio || 1, out = [];
    for (const id of ['map', 'barUp', 'bar', 'barKeys', 'barDown', 'mode', 'bpbar', 'fishbar', 'ring', 'toast', 'says', 'paused', 'blocks', 'painter', 'quick', 'anim', 'bpw']) {
      const el = document.getElementById(id);
      if (!el || el.hidden) continue;
      const look = getComputedStyle(el), r = el.getBoundingClientRect();
      if (look.display === 'none' || look.visibility === 'hidden' || r.width < 1 || r.height < 1) continue;
      out.push({ id, x1: Math.round(r.left * dpr), y1: Math.round(r.top * dpr), x2: Math.round(r.right * dpr), y2: Math.round(r.bottom * dpr) });
    }
    return out;
  },
  // Each creature kind's side for her reflexes: ally, neutral or enemy. A kind not named is neutral.
  sides() { return Object.assign({}, creatureSides); },
  // The face atlas: tiles in use and its room.
  atlas() { return atlasUse(); },
  save() { const d = world.save(); d.bag = bag.slice(); d.kept = keptKinds(); d.pieces = piecesSaved(); d.entNext = entities.next; d.clamps = [...kindClamps]; d.grass = grass.save(wearClock); d.wearing = wearingSaved(); d.spawns = spawner.save(); if (!world.flat) { d.name = mapName; d.life = lifeSaved(); } return d; },
  load(data, savedBlocks) {
    for (const made of savedBlocks || []) addBlock(made, true);
    if (!data) { drawBars(); return true; }
    spawner.clear(); world = new World(data.seed, blocks, { flat: !!data.flat }); world.load(data); spawner.load(data.spawns); bag.splice(0, bag.length, ...(data.bag || [])); piecesLoad(data.pieces, data.entNext, data.materials);
    kindClamps.clear(); for (const [k, cl] of Array.isArray(data.clamps) ? data.clamps : []) if (typeof k === 'string' && cl) kindClamps.set(k.replace(/^[^/]+/, kindNow), cl);
    if (data.name && !data.flat) mapName = data.name;
    // The blueprint world leaves her health as it was; a world loaded brings its own.
    if (!data.flat) lifeLoad(data.life);
    chunksReset(); keepKinds(data.kept); grass.load(data.grass, wearClock); wearingLoad(data.wearing);
    for (const [cell, m] of [...bitMeshes]) { scene.remove(m); m.geometry.dispose(); bitMeshes.delete(cell); }
    for (const cell of [...world.bits.keys()]) meshBits(cell);
    Object.assign(player.pos, world.spawn(8, 8)); keepChunks(true); drawMap(); return true;
  },
  paint(made, by) { made.by = by || 'you'; if (made.bits && !made.materials) made.materials = materialsSaved(); const b = addBlock(made); if (!b) return null; saved.push(made); tell({ did: 'save block', block: made, by: made.by }); return b.name; },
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
// The player's own figure in its own look, drawn only in the WEARING view; held in a fit there like hers.
const PLAYER_COLOURS = { hair: '#6a4426', top: '#d8d4c8', bottom: '#565e3c' };
const playerBody = makeBody(STOCK_BODY);
playerBody.root.visible = false; playerBody.tint(PLAYER_COLOURS); scene.add(playerBody.root);
let playerFit = null;
// A figure stands by its legs' turn; with parts grown in bits, bits under its feet are what it stands on.
function grownStand(body, groundY) {
  if (!body.grown().length) return 0;
  const sink = groundY - lowestY(body);
  if (sink > GROUND_SLACK) body.root.position.y += sink;
  return Math.max(0, sink);
}
function playerFigure() {
  if (playerBody.root.userData.held) return;
  playerBody.pose(playerFit ? playerFit.v : bodyPose(0, 0, false, false, 0));
  playerBody.root.position.set(player.pos.x, player.pos.y - legDrop(playerBody), player.pos.z);
  playerBody.root.rotation.set(0, player.yaw + Math.PI, 0);
  grownStand(playerBody, player.pos.y);
}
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
  herBoard.visible = her.on && her.look === 'picture'; if (!herBody.root.userData.held) herBody.root.visible = her.on && her.look === 'body';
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
  if (herBody.root.userData.held) return;
  if (her.fit) herBody.pose(her.fit.v); else herBody.pose(bodyPose(her.phase, her.stride, her.held.has('Crouch'), !her.ground && her.held_pose == null, her.pitch * 180 / Math.PI));
  herBody.root.position.set(her.pos.x, her.pos.y - legDrop(herBody), her.pos.z);
  herBody.root.rotation.set(0, her.yaw + Math.PI, 0);
  grownStand(herBody, her.pos.y);
}
// Worn things: on her body or a creature's, on its kind's attachment points (the animation maker's, else
// the stock ones), riding every clip. A fit holds the wearer still in a pose while things are moved over their fit.
const pointLib = new Map();
function pointsOn(body, kind) {
  if (!pointLib.has(kind)) { pointLib.set(kind, null); readFile('animations', kind, data => { if (data && Array.isArray(data.points)) pointLib.set(kind, data.points); }); }
  const list = pointLib.get(kind); if (!list) return;
  for (const p of body.points()) if (!list.some(q => q.name === p.name)) body.dropPoint(p.name);
  for (const p of list) body.setPoint(p.name, p);
}
function wearerOf(who) {
  if (who == null || who === 'her') return { key: 'her', body: herBody, kind: 'body', fit: v => { her.fit = v; } };
  if (who === 'you') return { key: 'you', body: playerBody, kind: 'body', fit: v => { playerFit = v; } };
  const c = creatureList.get(who) || creatureList.get(Number(who));
  return c ? { key: 'c' + who, body: c.walker.body, kind: c.walker.kind, fit: v => { c.fit = v; } } : null;
}
// A worn thing's own bits on one wearer (painted in the editor), else its stock ones.
const wornBitsOwn = new Map();
function wearMesh(name, wk) { const grid = wornBitsOwn.get(wk + '|' + name) || wearGrid(name); return grid ? new THREE.Mesh(bitGeometry(grid, -0.5, -0.5, -0.5, () => true), bitMat) : null; }
// A thing worn on the points it fits (a pair on both, keyed name:point), the wearer's offset kept from before.
const wornOwn = new Map();
const wornKeys = (body, name) => body.wornList().map(w => w.key).filter(k => k === name || k.startsWith(name + ':'));
function wearThing(who, name) {
  const w = wearerOf(who); if (!w || !WEARABLES[name]) return false;
  pointsOn(w.body, w.kind);
  const on = wearPoints(name, w.body.points().map(p => p.name)); if (!on) return false;
  for (const p of on) {
    const key = on.length > 1 ? name + ':' + p : name;
    w.body.wear(key, p, wearMesh(name, w.key), wearFit(name, w.kind));
    if (wornOwn.has(w.key + '|' + key)) w.body.wearOffset(key, wornOwn.get(w.key + '|' + key));
  }
  return true;
}
// The fit: the wearer held in a pose (T pose, sit, lie, aim) with no clip moving it; Confirm keeps each worn thing's
// offset for this wearer and lets it move again.
function fitHold(who, pose) {
  const w = wearerOf(who); if (!w) return null;
  const v = pose ? fitPose(pose) : null; if (pose && !v) return null;
  w.fit(v ? { name: pose, v } : null);
  const a = v && v.anchor, b = w.body.base;
  b.position.copy(w.body.baseHome); b.rotation.set(0, 0, 0);
  if (a) { b.position.add(new THREE.Vector3(a[0], a[1], a[2])); b.rotation.set(a[3] * Math.PI / 180, a[4] * Math.PI / 180, a[5] * Math.PI / 180, 'YXZ'); }
  if (v) w.body.pose(v);
  return v ? pose : null;
}
function fitConfirm(who) {
  const w = wearerOf(who); if (!w) return false;
  for (const x of w.body.wornList()) wornOwn.set(w.key + '|' + x.key, x.own);
  fitHold(who, null); return true;
}
Object.assign(placer, {
  // Worn things: one put on (her, or a creature by id) and taken off, what is worn, a wearer's offset on one; the fit
  // held in a pose (none lets go) and confirmed.
  wear: (who, name) => wearThing(who, String(name)),
  unwear(who, name) { const w = wearerOf(who); return !!w && wornKeys(w.body, String(name)).map(k => w.body.unwear(k)).some(Boolean); },
  worn(who) { const w = wearerOf(who); return w ? w.body.wornList() : null; },
  wearOffset(who, key, at, turn) { const w = wearerOf(who); return w ? w.body.wearOffset(String(key), at === undefined ? undefined : at === null ? null : { at, turn }) : null; },
  fitHold: (who, pose) => fitHold(who, pose == null ? null : String(pose)),
  fitConfirm: who => fitConfirm(who),
  fitPoses: () => FIT_POSES.slice(),
  points(who) { const w = wearerOf(who); return w ? w.body.points() : null; },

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
// A step of one block up or down is walked; a wall of two or more, or a drop of two, reads as deep, but not to a
// creature that climbs.
function depthAt(x, z, y, climb) {
  const cx = Math.floor(x), cz = Math.floor(z), cy = Math.round(y), water = blocks.byName.water.id;
  const open = b => b === AIR || !!(blocks.list[b].plant || blocks.list[b].marker);
  let n = 0;
  for (let k = cy; world.get(cx, k, cz) === water && n < 16; k++) n++;
  for (let k = cy - 1; world.get(cx, k, cz) === water && n < 16; k--) n++;
  if (n) return n - 0.12;
  if (climb) return 0;
  if (!open(world.get(cx, cy, cz))) return open(world.get(cx, cy + 1, cz)) ? 0 : Infinity;
  if (open(world.get(cx, cy - 1, cz))) return open(world.get(cx, cy - 2, cz)) ? Infinity : 0;
  return 0;
}
// A creature's clips put on, then each leg they leave alone reaching its foot again from where the body went.
function clipOn(c) { c.anim.apply(); if (c.walker.settle && !c.seat) c.walker.settle(c.anim.driven()); }
// A creature's pose kept on top of the ground it stands on (her figure and anyone seated keep their own).
function grounded(c) { if (c.walker.kind && c.walker.kind !== 'body' && !c.seat && !c.rag) keepAbove(c.walker.body, c.walker.y); }
// The world as a creature's feet and body read it (Medium 15): the first face a ray meets within its length, with
// where and which way it faces, or inside when it starts in a block.
const groundProbe = {
  solid: (x, y, z) => world.solid(x, y, z),
  ray(o, d, len) {
    let x = Math.floor(o.x), y = Math.floor(o.y), z = Math.floor(o.z);
    if (world.solid(x, y, z)) return { t: 0, inside: true, point: o.clone(), normal: null };
    const sx = Math.sign(d.x), sy = Math.sign(d.y), sz = Math.sign(d.z);
    const ex = sx ? Math.abs(1 / d.x) : Infinity, ey = sy ? Math.abs(1 / d.y) : Infinity, ez = sz ? Math.abs(1 / d.z) : Infinity;
    let tx = sx > 0 ? (x + 1 - o.x) * ex : sx < 0 ? (o.x - x) * ex : Infinity;
    let ty = sy > 0 ? (y + 1 - o.y) * ey : sy < 0 ? (o.y - y) * ey : Infinity;
    let tz = sz > 0 ? (z + 1 - o.z) * ez : sz < 0 ? (o.z - z) * ez : Infinity;
    for (let k = 0; k < 64; k++) {
      let t, n;
      if (tx <= ty && tx <= tz) { x += sx; t = tx; tx += ex; n = [-sx, 0, 0]; }
      else if (ty <= tz) { y += sy; t = ty; ty += ey; n = [0, -sy, 0]; }
      else { z += sz; t = tz; tz += ez; n = [0, 0, -sz]; }
      if (t > len) return null;
      if (world.solid(x, y, z)) return { t, inside: false, point: o.clone().addScaledVector(d, t), normal: new THREE.Vector3(n[0], n[1], n[2]) };
    }
    return null;
  }
};
function creatureTick(dt) {
  for (const c of creatureList.values()) {
    if (c.rag) { if (!c.held) ragTurn(c, dt); continue; }
    if (!c.held) { if (c.brain) c.brain.tick(dt); if (!c.seat) c.walker.step(dt, depthAt, groundProbe); recoilStep(c, dt); c.anim.step(dt); }
    if (c.anim.busy()) clipOn(c);
    if (c.fit) c.walker.body.pose(c.fit.v);
    grounded(c);
    if (c.twin) twinOf(c);
  }
  pieceTick(dt);
}
// A creature's or a piece's clips, one source for the game and the animation maker: the ones made in the maker for its
// kind (its animations file) over the seed ones of the same name, the stock clips or a sample piece's own.
const clipLib = new Map(), clipSeeds = new Map();
const clipSeed = kind => STOCK_CLIPS[kind] || clipSeeds.get(kind) || [];
function clipsOf(kind) {
  if (!clipLib.has(kind)) {
    clipLib.set(kind, clipSeed(kind).slice());
    readFile('animations', kind, data => { if (data && Array.isArray(data.clips)) clipLib.set(kind, clipSeed(kind).filter(c => !data.clips.some(m => m.name === c.name)).concat(data.clips)); });
  }
  return clipLib.get(kind);
}
// A piece's named states (771 A): its kind's saved poses, kept as the animation maker's States tab keeps them, over the
// seed ones of the same name.
const stateLib = new Map(), stateSeeds = new Map();
function statesOf(kind) {
  if (!stateLib.has(kind)) {
    const seed = stateSeeds.get(kind) || [];
    stateLib.set(kind, seed.slice());
    readFile('animations', kind, data => { if (data && Array.isArray(data.poses)) stateLib.set(kind, seed.filter(p => !data.poses.some(m => m.name === p.name)).concat(data.poses.filter(p => p && p.name && p.v))); });
  }
  return stateLib.get(kind);
}
function makeFigure(kind) {
  const bp = pieceKinds.get(kind);
  if (bp) return makeStill(makeBody(pieceSpec(bp, (cells, bits) => blueprintMeshes({ size: bp.size, cells, bits }))), kind);
  const w = kind === 'body' ? makeStill(makeBody(STOCK_BODY), 'body') : makeCreature(kind); if (w && kindSet[kind]) Object.assign(w, kindSet[kind]); return w;
}
// Each kind's Can climb and resistance to a stagger, changed from its own and kept.
const kindSet = (() => { try { return JSON.parse(localStorage.getItem('placer.creatureKinds') || '{}') || {}; } catch (e) { return {}; } })();
// The wire beside the blocks: a second body a little to the side, its blocks hidden, posed as the first each frame.
function twinOf(c) {
  const from = c.walker.body, to = c.twin, side = 1.5 * Math.max(0.3, ...c.walker.legs.map(l => Math.abs(l.rest.x))) * c.walker.scale + 0.6;
  for (const [name, j] of from.joints) { const t = to.joints.get(name); t.pivot.quaternion.copy(j.pivot.quaternion); t.pivot.position.copy(j.pivot.position); }
  to.base.position.copy(from.base.position); to.root.quaternion.copy(from.root.quaternion); to.root.scale.copy(from.root.scale);
  to.root.position.copy(from.root.position).add(new THREE.Vector3(Math.cos(c.walker.heading) * side, 0, -Math.sin(c.walker.heading) * side));
}
Object.assign(placer, {
  // A creature set down at x and z (or on dry ground ahead of the player), facing heading degrees; held, it only
  // walks when stepped. Its id comes back, or null for a kind there is none of or a spot deeper than its legs.
  creature(kind, x, z, heading, held) {
    kind = kindNow(kind); if (!CREATURES[kind] && kind !== 'body') return null;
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
    for (const [k, cl] of kindClamps) if (k.startsWith(walker.kind + '/')) walker.body.clamp(k.slice(walker.kind.length + 1), cl);
    brainFor(id);
    return id;
  },
  // Harm to a creature from a point (where the hitter is): its health down by amount; at 0 it dies and stays a ragdoll
  // where it falls; otherwise one roll (roll, or a random one) may knock it down, stagger it or make it flinch, each
  // likelier the bigger the hit. The push away grows with the harm.
  hurt(id, amount, from, by, roll) {
    const c = creatureList.get(id), n = Math.max(0, Number(amount) || 0), who = typeof by === 'string' || Number.isInteger(by) ? by : 'player';
    if (!c || !n) return null;
    if (c.rag && c.rag.dead) return { hp: 0, dead: true, knocked: false };
    const hp = c.hp = Math.max(0, healthOf(c) - n), at = new THREE.Vector3(c.walker.x, (c.walker.y || 0) + 0.4, c.walker.z);
    const way = Array.isArray(from) && from.length === 3 ? at.clone().sub(new THREE.Vector3(...from.map(Number))) : new THREE.Vector3(Math.sin(c.walker.heading), 0, Math.cos(c.walker.heading)).negate();
    way.y = 0; if (way.lengthSq() < 1e-9) way.set(0, 0, 1);
    const hard = Math.min(n, 4), push = way.normalize().multiplyScalar(1.5 + hard).add(new THREE.Vector3(0, 1 + hard * 0.5, 0)).toArray();
    wakeCreature(id);
    if (hp <= 0) {
      ragStart(c, push, Infinity, true);
      tell({ did: 'died', id, kind: c.walker.kind, by: who }); if (c.brain) c.brain.event('died', { by: who });
      return { hp: 0, dead: true, knocked: false };
    }
    const r = Number.isFinite(roll) ? roll : Math.random(), took = r < HIT_CHANCE.knock(n) ? 'knock' : r < HIT_CHANCE.stagger(n) ? 'stagger' : r < HIT_CHANCE.flinch(n) ? 'flinch' : '';
    if (took === 'knock') ragStart(c, push, KNOCK_SECS, false);
    else if (took) { const R = RECOIL[took], w = way.clone().normalize().multiplyScalar(R.dist / R.secs); c.recoil = { vx: w.x, vz: w.z, left: R.secs }; }
    tell({ did: 'hurt', id, hp, by: who, took });
    return { hp, dead: false, knocked: took === 'knock', took };
  },
  // A ragdoll for secs (0 or less until let go) pushed by push, or false to get back up; the dead stay down.
  ragdoll(id, secs, push) {
    const c = creatureList.get(id); if (!c) return false;
    wakeCreature(id);
    if (secs === false || secs === 'off') { if (c.rag && !c.rag.dead && !c.rag.rise) ragUp(c); return true; }
    const s = Number(secs); ragStart(c, Array.isArray(push) && push.length === 3 ? push.map(Number) : [0, 0, 0], s > 0 ? s : Infinity, false);
    return true;
  },
  // Its health, its kind's most, dead, and down (a ragdoll now).
  creatureHealth(id) { const c = creatureList.get(id); return c ? { hp: healthOf(c), max: KIND_HEALTH[c.walker.kind] || KIND_HEALTH_ELSE, dead: !!(c.rag && c.rag.dead), down: !!c.rag } : null; },
  creatures() { return [...creatureList].map(([id, c]) => ({ id, kind: c.walker.kind, x: c.walker.x, z: c.walker.z, heading: c.walker.heading * 180 / Math.PI, moving: c.walker.moving })); },
  // A kind's Can climb and resistance as they stand, changed by any given and kept; its creatures take them at once.
  creatureKind(kind, set) {
    const one = CREATURES[kind]; if (!one) return null;
    const now = Object.assign({ climb: !!one.gait.climb, resist: one.gait.resist != null ? one.gait.resist : 0.3 }, kindSet[kind] || {});
    if (set && typeof set === 'object') {
      if (typeof set.climb === 'boolean') now.climb = set.climb;
      if (Number.isFinite(set.resist)) now.resist = Math.max(0, set.resist);
      kindSet[kind] = now;
      try { localStorage.setItem('placer.creatureKinds', JSON.stringify(kindSet)); } catch (e) {}
      for (const c of creatureList.values()) if (c.walker.kind === kind) Object.assign(c.walker, now);
    }
    return now;
  },
  // Where it is and which way is up for it, whether it is falling.
  creatureAt(id) { const c = creatureList.get(id); if (!c) return null; const u = c.walker.up || { x: 0, y: 1, z: 0 }; return { x: c.walker.x, y: c.walker.y || 0, z: c.walker.z, up: [u.x, u.y, u.z], falling: !!c.walker.falling }; },
  // A hit: stagger against its kind's resistance (past it, a climber lets go and falls, one on the ground is knocked
  // by knock [x, y, z]); a flinch stops an attack it is playing. What happened comes back.
  creatureHit(id, hit) {
    const c = creatureList.get(id); if (!c || !hit || typeof hit !== 'object') return null;
    const knock = Array.isArray(hit.knock) && hit.knock.length === 3 && hit.knock.every(Number.isFinite) ? hit.knock : null;
    const got = c.walker.hit ? c.walker.hit(hit.stagger, knock) : 'held';
    let stopped = 0;
    if (hit.flinch) for (const [layer, name] of c.anim.playing()) if (/attack/i.test(name) && c.anim.stop(layer)) stopped++;
    c.wake = true;
    tell({ did: 'hit', id, got, stopped, by: 'world' });
    return { got, stopped };
  },
  // Stepped by seconds; free, it walks straight on without reading the way ahead.
  creatureStep(id, seconds, free) {
    const c = creatureList.get(id); if (!c || !(seconds >= 0)) return false;
    for (let t = 0; t < seconds - 1e-9; t += 1 / 30) {
      const dt = Math.min(1 / 30, seconds - t);
      if (c.rag) { ragTurn(c, dt); continue; }
      c.walker.step(dt, free ? null : depthAt, free ? null : groundProbe); recoilStep(c, dt); c.anim.step(dt);
      if (c.anim.busy()) clipOn(c);
      grounded(c);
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
    const c = creatureList.get(id), o = opts || {}; if (!c) return pieceList.has(id) && mode === 'set' ? pieceSetAngle(id, joint, o.angles) : [];
    return c.anim.setJoint(joint, mode, { strength: Number.isFinite(o.strength) ? o.strength : undefined, below: !!o.below, fade: Number.isFinite(o.fade) ? o.fade : 0, layer: o.layer, angles: o.angles, out: o.out });
  },
  // A joint's clamp on one creature or piece (limits per axis in degrees, a top speed per axis in blocks a second), or
  // with all, the default for every one of its kind; one's own wins over its kind's. null lets it go.
  clampJoint(id, joint, clamp, all) {
    const c = creatureList.get(id), rec = pieceList.get(id), kind = c ? c.walker.kind : rec && rec.kind;
    if (!kind || typeof joint !== 'string' || !joint) return false;
    const cl = clamp ? { limits: Array.isArray(clamp.limits) ? clamp.limits : null, speed: Array.isArray(clamp.speed) ? clamp.speed : null } : null;
    if (c && !c.walker.body.joints.has(joint)) return false;
    if (rec && !pieceBp(rec).joints.some(j => j.name === joint)) return false;
    if (all) { if (cl) kindClamps.set(kind + '/' + joint, cl); else kindClamps.delete(kind + '/' + joint); }
    else if (c) c.clamps = Object.assign(c.clamps || {}, { [joint]: cl });
    else rec.clamps = Object.assign(rec.clamps || {}, { [joint]: cl });
    for (const o of creatureList.values()) if (o.walker.kind === kind) o.walker.body.clamp(joint, clampOf(o.clamps, kind, joint));
    return true;
  },
  // A lock on a creature's or piece's joint: the health it takes to break, whole again; null takes it off.
  lockJoint(id, joint, health) {
    const t = jointOwner(id, joint); if (!t) return false;
    const h = Number(health);
    t.o.locks = Object.assign(t.o.locks || {}, { [joint]: Number.isFinite(h) && h > 0 ? { hp: h, max: h } : null });
    if (t.c) t.c.anim.setJoint(joint, 'animated', { fade: 0.3 });
    return true;
  },
  // Its lock as it stands: health left, the most, broken; null with none.
  lockOf(id, joint) { const t = jointOwner(id, joint), l = t && t.o.locks && t.o.locks[joint]; return l ? { hp: l.hp, max: l.max, broken: l.hp <= 0, tough: t.c ? 1 : lockTough(pieceKinds.get(t.o.kind), joint) } : null; },
  // A hit from a point, so hard: a lock on the joint loses that much health over its toughness and, broken, lets it go
  // free (a creature's limp as a pendulum); a free joint swings away from the hitter, a piece's to its next quarter.
  hitJoint(id, joint, from, force = 1) {
    const t = jointOwner(id, joint), f = Math.max(0, Number(force) || 0); if (!t || !Array.isArray(from)) return null;
    const l = t.o.locks && t.o.locks[joint], by = typeof from.by === 'string' ? from.by : 'player';
    // Its graph's Damaged event, on every hit: the joint, how hard, by whom, its lock's health left, broken by this one.
    const hurt = (left, broke) => { const brain = t.c ? t.c.brain : t.o.brain || pieceBrain(t.o); if (brain) brain.event('damaged', { part: joint, amount: f, by, 'lock left': left, 'lock broken': broke }); };
    if (l && l.hp > 0) {
      l.hp = Math.max(0, Math.round((l.hp - f / (t.c ? 1 : lockTough(pieceKinds.get(t.o.kind), joint))) * 1000) / 1000);
      if (l.hp > 0) { hurt(l.hp, false); return { did: 'lock held', hp: l.hp }; }
      if (t.c) t.c.anim.setJoint(joint, 'limp', { strength: 0 });
      tell({ did: 'lock broken', joint, by }); hurt(0, true);
      return { did: 'lock broken', hp: 0 };
    }
    hurt(l ? 0 : null, false);
    if (t.c) {
      const j = t.c.walker.body.joints.get(joint); t.c.walker.body.root.updateMatrixWorld(true);
      const end = j.pivot.localToWorld(j.bone.clone()), way = end.clone().sub(new THREE.Vector3(...from)); if (way.lengthSq() < 1e-9) way.set(0, 1, 0);
      t.c.anim.hit(joint, way.normalize().multiplyScalar(3 * f).toArray());
      return { did: 'swung' };
    }
    return pieceHitSwing(id, joint, from) ? { did: 'swung' } : { did: 'held' };
  },
  // Mending a lock by an amount, up to its most; a broken one mended holds again. The hook matter will feed: what it
  // costs is not made yet. Its health after comes back, or null with no lock.
  repairLock(id, joint, amount) {
    const t = jointOwner(id, joint), l = t && t.o.locks && t.o.locks[joint]; if (!l) return null;
    const was = l.hp; l.hp = Math.min(l.max, l.hp + Math.max(0, Number(amount) || 0));
    if (was <= 0 && l.hp > 0 && t.c) t.c.anim.setJoint(joint, 'animated', { fade: 0.3 });
    return l.hp;
  },
  // What holds a creature's or piece's joint now: its limits and top speed.
  jointClamp(id, joint) {
    const c = creatureList.get(id), rec = pieceList.get(id);
    if (c) return c.walker.body.joints.has(joint) ? { limits: c.walker.body.limitsOf(joint), speed: c.walker.body.speedOf(joint) } : null;
    const j = rec && pieceBp(rec).joints.find(k => k.name === joint); if (!j) return null;
    const cl = clampOf(rec.clamps, rec.kind, joint);
    return { limits: (cl && cl.limits) || j.limits || [[-180, 180], [-180, 180], [-180, 180]], speed: (cl && cl.speed) || j.speed || null };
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
  if (c.rag) return c.rag.dead && c.rag.lying && c.rag.deadFor > RAG_THINK ? Infinity : 0;
  if (!c.walker.settled || c.anim.busy() || c.said && c.said.until > performance.now()) return 0;
  const idle = c.brain ? c.brain.idleFor() : Infinity;
  return idle > 0 ? sim.steps + (idle === Infinity ? Infinity : Math.max(1, Math.floor(idle / SIM_DT + 1e-9))) : 0;
}
function wakeCreature(id) { const c = creatureList.get(id); if (c) c.wake = true; }
const tracked = (id, c) => (c.brain && c.brain.captured) || (blueprinting.on && blueprinting.st.watch === id);
// Ragdolls: a creature killed or knocked hard goes limp at every joint and falls as one body, its points (each joint,
// bone end and corner of its body's own blocks) kept out of solid cells, tipping over an edge when its middle is past
// what holds it up, then lies still; knocked, it gets back up after. Each limb's end keeps out of the blocks itself.
const KIND_HEALTH = { spider: 4, chicken: 3, fox: 6, ferret: 4, body: 10, crystalRex: 30, trex: 30 }, KIND_HEALTH_ELSE = 5, HELD_HARM = { axe: 3, pickaxe: 2, shovel: 2 };
// A hit's harm by what is held: an empty hand 1, the tools above, an item with its own harm (a weapon, a bow) that.
const harmOf = name => { const it = items.find(i => i.name === name); return (it && it.harm) || HELD_HARM[name] || 1; };
// Chances by a hit's harm (804): knocked down, else staggered back, else a flinch; one roll picks, so they never stack.
const HIT_CHANCE = { knock: n => Math.min(0.8, 0.25 * n), stagger: n => Math.min(0.9, 0.2 + 0.2 * n), flinch: n => Math.min(0.95, 0.5 + 0.15 * n) };
const RECOIL = { stagger: { secs: 0.4, dist: 0.6 }, flinch: { secs: 0.15, dist: 0.15 } };
// A stagger's or flinch's push for dt, stopped by a block in the way.
function recoilStep(c, dt) {
  const r = c.recoil; if (!r) return;
  const d = Math.min(dt, r.left), dx = r.vx * d, dz = r.vz * d, y = (c.walker.y || 0) + 0.3;
  const u = 0.3 / (Math.hypot(r.vx, r.vz) || 1);
  if (!ragSolid(c.walker.x + dx + r.vx * u, y, c.walker.z + dz + r.vz * u)) c.walker.shove(dx, dz); else r.left = 0;
  if ((r.left -= d) <= 0) c.recoil = null;
}
const KNOCK_SECS = 1.6, RAG_G = 14, RAG_DT = 1 / 60, RAG_THINK = 3, RAG_RISE = 0.5;
const healthOf = c => (c.hp != null ? c.hp : (c.hp = KIND_HEALTH[c.walker.kind] || KIND_HEALTH_ELSE));
const ragSolid = (x, y, z) => { const cx = Math.floor(x), cy = Math.floor(y), cz = Math.floor(z), b = world.get(cx, cy, cz); return world.floor(cy) || world.bits.has(cx + ',' + cy + ',' + cz) || (b !== AIR && !blocks.list[b].liquid && !blocks.list[b].plant); };
function ragPoints(c) {
  const body = c.walker.body, out = [body.base.getWorldPosition(new THREE.Vector3())]; body.root.updateMatrixWorld(true);
  for (const j of body.joints.values()) out.push(j.pivot.getWorldPosition(new THREE.Vector3()), j.pivot.localToWorld(j.bone.clone()));
  for (const m of body.solids) {
    if (!m.visible || !m.geometry || m.parent !== body.base) continue;
    if (!m.geometry.boundingBox) m.geometry.computeBoundingBox();
    const b = m.geometry.boundingBox, lo = b.min.clone().lerp(b.max, 0.05), hi = b.max.clone().lerp(b.min, 0.05);
    for (let k = 0; k < 8; k++) out.push(m.localToWorld(new THREE.Vector3(k & 1 ? hi.x : lo.x, k & 2 ? hi.y : lo.y, k & 4 ? hi.z : lo.z)));
  }
  return out;
}
// A point well inside a block (by more than e on every side): what a ragdoll must never end in.
const ragDeep = (p, e) => [[0, 0, 0], [e, 0, 0], [-e, 0, 0], [0, e, 0], [0, -e, 0], [0, 0, e], [0, 0, -e]].every(([a, b, k]) => ragSolid(p.x + a, p.y + b, p.z + k));
function ragStart(c, push, secs, dead) {
  const v = new THREE.Vector3(...push), spin = new THREE.Vector3(0, 1, 0).cross(new THREE.Vector3(v.x, 0, v.z)).multiplyScalar(0.5);
  if (c.rag) { c.rag.v.add(v); c.rag.w.add(spin); c.rag.dead = c.rag.dead || dead; c.rag.left = c.rag.dead ? Infinity : Math.max(c.rag.left, secs); c.rag.lying = false; c.rag.still = 0; return; }
  c.rag = { v, w: spin, left: dead ? Infinity : secs, dead: !!dead, deadFor: 0, still: 0, held: 0, lying: false, rise: null };
  for (const n of c.walker.body.joints.keys()) c.anim.setJoint(n, 'limp', { strength: 0.04 });
  c.walker.body.blockedAt = p => ragSolid(p.x, p.y, p.z);
}
// A fall step: gravity, the push and its spin about the middle of its points, then every point out of the blocks: up
// out of a floor, sideways out of a wall; where it touches, its weight tips it over the edge of what holds it when its
// middle is past that, and rubbing slows it to lying still.
function ragFall(c, d) {
  const r = c.rag, root = c.walker.body.root, mid = ps => ps.reduce((s, p) => s.add(p), new THREE.Vector3()).divideScalar(ps.length);
  r.v.y -= RAG_G * d;
  const m = mid(ragPoints(c)).addScaledVector(r.v, d); root.position.addScaledVector(r.v, d);
  const a = r.w.length() * d;
  if (a > 1e-9) { const q = new THREE.Quaternion().setFromAxisAngle(r.w.clone().normalize(), a); root.position.sub(m).applyQuaternion(q).add(m); root.quaternion.premultiply(q); }
  const { touch, side } = ragOut(c);
  if (side.x) r.v.x = 0; if (side.z) r.v.z = 0;
  if (touch.length) {
    if (r.v.y < 0) r.v.y = -r.v.y * 0.15;
    r.v.x *= Math.exp(-6 * d); r.v.z *= Math.exp(-6 * d);
    const at = mid(ragPoints(c)), base = mid(touch.map(p => p.clone())), off = new THREE.Vector3(at.x - base.x, 0, at.z - base.z);
    const spread = Math.max(...touch.map(p => Math.hypot(p.x - base.x, p.z - base.z))), past = Math.max(0, off.length() - spread);
    if (past > 0 || touch.length < 3) r.w.add(off.clone().cross(new THREE.Vector3(0, -1, 0)).multiplyScalar(RAG_G * d / Math.max(0.15, at.distanceToSquared(base))));
    r.w.multiplyScalar(Math.exp(-6 * d));
    r.held += d; r.still = r.v.length() < 0.35 && r.w.length() < 0.8 ? r.still + d : 0;
    if (r.still > 0.3 || r.held > 4) { r.lying = true; r.v.set(0, 0, 0); r.w.set(0, 0, 0); }
  }
  root.updateMatrixWorld(true);
}
// Every point out of the blocks by moving the whole body: up out of a floor, sideways out of a wall toward its own
// middle (never on through a thin wall); the points on a floor come back.
function ragOut(c) {
  const root = c.walker.body.root, pts = ragPoints(c), touch = [], side = new THREE.Vector3(); let up = 0;
  const at = pts.reduce((s, p) => s.add(p), new THREE.Vector3()).divideScalar(pts.length);
  for (const p of pts) {
    if (!ragSolid(p.x, p.y, p.z)) continue;
    const cx = Math.floor(p.x), cy = Math.floor(p.y), cz = Math.floor(p.z);
    if (!ragSolid(p.x, cy + 1.01, p.z)) { up = Math.max(up, cy + 1 - p.y); touch.push(p); continue; }
    const free = [[cx - 1e-3 - p.x, 0, cx - 1], [cx + 1 + 1e-3 - p.x, 0, cx + 1], [cz - 1e-3 - p.z, 2, cz - 1], [cz + 1 + 1e-3 - p.z, 2, cz + 1]]
      .filter(([, ax, n]) => !(ax === 0 ? ragSolid(n + 0.5, p.y, p.z) : ragSolid(p.x, p.y, n + 0.5)));
    const home = free.filter(([o, ax]) => Math.sign(o) === Math.sign(ax === 0 ? at.x - p.x : at.z - p.z)), ways = (home.length ? home : free).sort((u, w) => Math.abs(u[0]) - Math.abs(w[0]));
    if (ways.length) { const [o, ax] = ways[0], k = ax === 0 ? 'x' : 'z'; if (Math.abs(o) > Math.abs(side[k])) side[k] = o; }
  }
  root.position.y += up; root.position.x += side.x; root.position.z += side.z; root.updateMatrixWorld(true);
  return { touch, side };
}
function ragTurn(c, dt) {
  const r = c.rag;
  for (let left = dt; left > 1e-9 && c.rag; left -= RAG_DT) {
    const d = Math.min(RAG_DT, left);
    if (r.rise) { ragRising(c, d); continue; }
    if (r.dead) r.deadFor += d;
    if (r.dead && r.lying && r.deadFor > RAG_THINK) return;
    if (!r.lying) ragFall(c, d);
    c.anim.step(d); c.anim.apply(); ragOut(c);
    if (!r.dead && (r.left -= d) <= 0 && (r.lying || r.left < -3)) ragUp(c);
  }
}
// Getting up: its clips faded back in while it turns upright, facing the way it lies, and stands on the ground there.
function ragUp(c) {
  const root = c.walker.body.root, f = new THREE.Vector3(0, 0, 1).applyQuaternion(root.quaternion), heading = Math.atan2(f.x, f.z) || 0;
  const x = root.position.x, z = root.position.z; let y = Math.floor(root.position.y + 1);
  for (let k = 0; k < 8 && !ragSolid(x, y - 0.5, z); k++) y--;
  c.rag.rise = { t: 0, from: root.quaternion.clone(), to: new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(0, 1, 0), heading), y0: root.position.y, y, x, z, heading };
  for (const n of c.walker.body.joints.keys()) c.anim.setJoint(n, 'animated', { fade: RAG_RISE });
  c.walker.body.blockedAt = null;
}
function ragRising(c, d) {
  const s = c.rag.rise, root = c.walker.body.root; s.t = Math.min(1, s.t + d / RAG_RISE);
  root.quaternion.slerpQuaternions(s.from, s.to, s.t); root.position.set(s.x, s.y0 + (s.y - s.y0) * s.t, s.z);
  c.anim.step(d); c.anim.apply(); if (s.t < 1) { const was = root.position.y; ragOut(c); s.y0 += root.position.y - was; }
  if (s.t >= 1) { c.rag = null; c.walker.place(s.x, s.y, s.z, s.heading); }
}
// A ragdoll site at X, Y, Z: a stone floor, a plank deck one block up at its near end to fall from, a wall three high at its far end;
// what was there kept to put back.
function ragSite(X, Y, Z) {
  const was = [], pieces = new Set(), stone = blocks.byName.stone.id, planks = blocks.byName.planks.id;
  for (let x = X - 1; x <= X + 12; x++) for (let z = Z - 7; z <= Z + 3; z++) for (let y = Y - 1; y <= Y + 5; y++) {
    was.push([x, y, z, world.get(x, y, z)]);
    world.set(x, y, z, y === Y && x <= X + 4 ? planks : y === Y - 1 || (x === X + 11 && y <= Y + 2) ? stone : AIR, 'test');
    pieces.add(Math.floor(x / CHUNK) + ',' + Math.floor(y / CHUNK) + ',' + Math.floor(z / CHUNK));
  }
  return { X, Y, Z, was, pieces };
}
function ragSiteGone(s) {
  for (const [x, y, z, b] of s.was) world.set(x, y, z, b, 'test');
  for (const k of s.pieces) { const [cx, cy, cz] = k.split(',').map(Number); meshChunk(cx, cy, cz); }
}
// Set down held (stepped only by hand) at x, y, z facing +x.
function ragPut(kind, x, y, z) { const id = placer.creature(kind, x, z, 90, true); if (id != null) creatureList.get(id).walker.place(x, y, z, Math.PI / 2); return id; }
// The ragdoll pictures: a spider and a fox killed on the deck, falling off it, lying; a fox knocked into the wall that
// gets up and walks on. Seen side on and close; 'run' steps to the moment named.
const ragShot = { site: null, ids: null, cam: null };
function ragScene(what, until) {
  if (what === 'build') {
    if (ragShot.site) ragScene('clear');
    const s = ragShot.site = ragSite(Math.floor(player.pos.x) + 4, Math.floor(player.pos.y), Math.floor(player.pos.z));
    for (const k of s.pieces) { const [cx, cy, cz] = k.split(',').map(Number); meshChunk(cx, cy, cz); }
    ragShot.ids = { spider: ragPut('spider', s.X + 3, s.Y + 1, s.Z - 1.2), fox: ragPut('fox', s.X + 3, s.Y + 1, s.Z + 1.2), knocked: ragPut('fox', s.X + 9.3, s.Y, s.Z) };
    ragShot.cam = [new THREE.Vector3(s.X + 5.6, s.Y + 2.8, s.Z - 5.6), new THREE.Vector3(s.X + 5.6, s.Y + 0.3, s.Z)];
    document.body.classList.add('filming');
    return Object.assign({ X: s.X, Y: s.Y, Z: s.Z }, ragShot.ids);
  }
  if (what === 'run') {
    const s = ragShot.site, ids = ragShot.ids; if (!s) return null;
    const pair = [ids.spider, ids.fox], fall = pair.map(id => creatureList.get(id)), k = creatureList.get(ids.knocked), from = [s.X, s.Y + 1.5, s.Z];
    // Points deep in a block counted only on bodies still limp; one up and walking is the walker's, checked with the feet.
    const deep = cs => cs.reduce((n, c) => n + (c && c.rag ? ragPoints(c).filter(p => ragDeep(p, 0.1)).length : 0), 0);
    const step = (list, secs, done) => { let t = 0; for (; t < secs && !(done && done()); t += 1 / 30) for (const id of list) placer.creatureStep(id, 1 / 30); return +t.toFixed(2); };
    let t = 0, ok = true;
    if (until === 'hit') { for (const id of pair) placer.hurt(id, 99, [from[0], from[1], creatureList.get(id).walker.z], 'test'); t = step(pair, 0.1); }
    else if (until === 'tumbling') t = step(pair, 0.6);
    else if (until === 'lying') { t = step(pair, 8, () => fall.every(c => c.rag && c.rag.lying)); ok = fall.every(c => c.rag && c.rag.lying); }
    else if (until === 'knocked') {
      for (const id of pair) placer.creatureGone(id); ids.spider = ids.fox = null;
      ragShot.cam = [new THREE.Vector3(s.X + 9.4, s.Y + 1.9, s.Z - 3.4), new THREE.Vector3(s.X + 9.6, s.Y + 0.4, s.Z)];
      placer.hurt(ids.knocked, 2, [s.X + 7, s.Y + 0.5, s.Z], 'test', 0); t = step([ids.knocked], 0.25);
    } else if (until === 'wall') { t = step([ids.knocked], 6, () => k.rag && (k.rag.lying || k.rag.rise)); ok = !!k.rag; }
    else if (until === 'rising') { t = step([ids.knocked], 6, () => k.rag && k.rag.rise && k.rag.rise.t > 0.4); ok = !!(k.rag && k.rag.rise); }
    else if (until === 'up') { t = step([ids.knocked], 3, () => !k.rag); ok = !k.rag; if (ok) k.walker.go(-Math.PI / 2, 1); t += step([ids.knocked], 1.2); }
    else return null;
    return { ok, seconds: t, deep: deep(fall.concat([k])) };
  }
  if (what === 'clear') {
    if (ragShot.ids) for (const id of Object.values(ragShot.ids)) if (id != null) placer.creatureGone(id);
    if (ragShot.site) ragSiteGone(ragShot.site);
    ragShot.site = ragShot.ids = ragShot.cam = null; document.body.classList.remove('filming'); drawMap();
    return true;
  }
  return null;
}
placer.ragScene = (what, until) => ragScene(String(what), String(until || ''));
// The creature pictures: her figure, a fox, the crab and the cerbear in a row on a flat floor, turned to face the camera,
// side on and from behind; then one alone walking, and playing its attack clips, stepped by hand, the camera beside it.
// The crab's face is on its side, so it turns a quarter less.
const beastShot = { site: null, ids: {}, one: null };
function beastScene(what, arg) {
  const s = beastShot.site, ids = beastShot.ids, put = (kind, x, h) => {
    const t = beastShot.site, id = placer.creature(kind, t.X + 2.5, t.Z - 4.5, 0, true); if (id != null) creatureList.get(id).walker.place(x, t.Y, t.Z + 0.5, h); return id;
  };
  const face = H => { for (const [k, id] of Object.entries(ids)) { const w = creatureList.get(id).walker; w.place(w.x, w.y, w.z, k === 'crab' ? H - Math.PI / 2 : H); placer.creatureStep(id, 0); } return true; };
  if (what === 'build') {
    if (ragShot.site) ragScene('clear'); if (s) beastScene('clear');
    const t = beastShot.site = ragSite(Math.floor(player.pos.x) + 4, Math.floor(player.pos.y), Math.floor(player.pos.z));
    for (let x = t.X - 1; x <= t.X + 12; x++) for (let z = t.Z - 7; z <= t.Z + 3; z++) for (let y = t.Y; y <= t.Y + 2; y++) world.set(x, y, z, AIR, 'test');
    for (const k of t.pieces) { const [cx, cy, cz] = k.split(',').map(Number); meshChunk(cx, cy, cz); }
    beastShot.ids = { her: put('body', t.X + 10.2, Math.PI), fox: put('fox', t.X + 8.9, Math.PI), crab: put('crab', t.X + 6.4, Math.PI / 2), cerbear: put('cerbear', t.X + 3.2, Math.PI) };
    if (Object.values(beastShot.ids).some(id => id == null)) return null;
    ragShot.cam = [new THREE.Vector3(t.X + 6.7, t.Y + 2.2, t.Z - 7.5), new THREE.Vector3(t.X + 6.7, t.Y + 0.85, t.Z + 0.5)];
    document.body.classList.add('filming'); face(Math.PI);
    const tall = id => { const b = new THREE.Box3().setFromObject(creatureList.get(id).walker.body.root); return [b.max.x - b.min.x, b.max.y - b.min.y, b.max.z - b.min.z].map(v => +v.toFixed(2)); };
    return Object.fromEntries(Object.entries(beastShot.ids).map(([k, id]) => [k, tall(id)]));
  }
  if (!s) return null;
  if (what === 'front') return face(Math.PI);
  if (what === 'side') return face(Math.PI / 2);
  if (what === 'back') return face(0);
  if (what === 'stage') {
    for (const id of Object.values(ids)) placer.creatureGone(id); if (beastShot.one != null) placer.creatureGone(beastShot.one);
    beastShot.ids = {}; beastShot.low = false; beastShot.one = put(arg, s.X + 1.5, Math.PI / 2); if (beastShot.one == null) return null;
    beastScene('cam'); return { kind: arg };
  }
  const c = beastShot.one != null ? creatureList.get(beastShot.one) : null; if (!c) return null;
  if (what === 'lowcam') { const x = c.walker.x; beastShot.low = true; ragShot.cam = [new THREE.Vector3(x + 0.3, s.Y + 0.35, s.Z - 5.6), new THREE.Vector3(x + 0.3, s.Y + 1.0, s.Z + 0.5)]; return true; }
  if (what === 'cam' && beastShot.low) return beastScene('lowcam');
  if (what === 'cam') { const x = c.walker.x; ragShot.cam = [new THREE.Vector3(x + 0.3, s.Y + 1.7, s.Z - 5.2), new THREE.Vector3(x + 0.3, s.Y + 0.8, s.Z + 0.5)]; return true; }
  if (what === 'walk') { c.walker.go(Math.PI / 2, 1); placer.creatureStep(beastShot.one, Number(arg) || 0.25); beastScene('cam'); return { x: +c.walker.x.toFixed(2) }; }
  if (what === 'play') { c.walker.halt(); placer.creatureStep(beastShot.one, 0.4); return { layer: placer.playClip(beastShot.one, String(arg), 1) }; }
  if (what === 'step') { placer.creatureStep(beastShot.one, Number(arg) || 0.2); return true; }
  if (what === 'clear') {
    for (const id of Object.values(ids)) placer.creatureGone(id); if (beastShot.one != null) placer.creatureGone(beastShot.one);
    ragSiteGone(s); beastShot.site = beastShot.one = ragShot.cam = null; beastShot.ids = {}; document.body.classList.remove('filming'); drawMap();
    return true;
  }
  return null;
}
placer.beastScene = (what, arg) => beastScene(String(what), arg);
// How far under or above the ground each creature goes walking and through each clip, as the self-test reads it.
placer.groundReport = () => { const out = []; groundChecks(out); return out; };
// The big creature pictures (the crystal rex): on the ground where the other creature pictures are taken, cleared wide and
// tall enough for it and nothing behind it touched, so the world stands round it. Her figure, a fox and the cerbear in a
// row beside the beast, side on ('side') or turned three-quarters toward the camera ('three'); then the beast alone to
// walk and play its clips as beastScene does, the camera stepped back to take it all in.
const bigShot = { site: null, ids: {}, one: null };
function bigScene(what, arg) {
  const s = bigShot.site;
  const put = (kind, x, h, dz = 0) => { const id = placer.creature(kind, s.X + 2.5, s.Z - 4.5, 0, true); if (id != null) creatureList.get(id).walker.place(x, s.Y, s.Z + 0.5 + dz, h); return id; };
  const gone = () => { for (const id of Object.values(bigShot.ids)) placer.creatureGone(id); if (bigShot.one != null) placer.creatureGone(bigShot.one); bigShot.ids = {}; bigShot.one = null; };
  if (what === 'build') {
    if (ragShot.site) ragScene('clear'); if (beastShot.site) beastScene('clear'); if (s) bigScene('clear');
    const X = Math.floor(player.pos.x) + 4, Y = Math.floor(player.pos.y), Z = Math.floor(player.pos.z), was = [], pieces = new Set(), stone = blocks.byName.stone.id;
    // A world boss ({ boss: kind }) gets a far bigger floor, cleared up past its height and back to the camera.
    const boss = arg && !Array.isArray(arg) && typeof arg === 'object' ? String(arg.boss) : null;
    const [x0, x1, z0, z1, h] = boss ? [X - 18, X + 34, Z - 34, Z + 12, 20] : [X - 6, X + 26, Z - 17, Z + 3, 11];
    for (let x = x0; x <= x1; x++) for (let z = z0; z <= z1; z++) for (let y = Y - 1; y <= Y + h; y++) {
      was.push([x, y, z, world.get(x, y, z)]); world.set(x, y, z, y === Y - 1 ? stone : AIR, 'test');
      pieces.add(Math.floor(x / CHUNK) + ',' + Math.floor(y / CHUNK) + ',' + Math.floor(z / CHUNK));
    }
    bigShot.site = { X, Y, Z, was, pieces };
    for (const k of pieces) { const [cx, cy, cz] = k.split(',').map(Number); meshChunk(cx, cy, cz); }
    // A row of kinds (the demons): her, the fox and the cerbear first, each kind after them side by side with a gap, the
    // camera stepped back to take in the row.
    if (Array.isArray(arg)) {
      bigShot.ids = { her: bigScene('put', ['body', X + 0.5]), fox: bigScene('put', ['fox', X + 2.2]), cerbear: bigScene('put', ['cerbear', X + 4.8]) };
      let at = X + 7;
      for (const k of arg.map(String)) {
        const id = bigShot.ids[k] = bigScene('put', [k, at]); if (id == null) return null;
        const w = creatureList.get(id).walker, b = new THREE.Box3().setFromObject(w.body.root);
        w.place(w.x + at - b.min.x, Y, w.z, Math.PI / 2); at += b.max.x - b.min.x + 0.9;
      }
      const mid = (X + at) / 2, back = Math.max(4.5, (at - X + 2) * 0.52);
      ragShot.cam = [new THREE.Vector3(mid, Y + 1.7, Z + 0.5 - back), new THREE.Vector3(mid, Y + 1.0, Z + 0.5)];
    } else if (boss) {
      // The boss facing along the row with its front 2.5 blocks behind her, the fox and the cerbear; the camera back far
      // enough to take in its length and its height.
      const id = bigShot.ids[boss] = bigScene('put', [boss, X + 8]); if (id == null) return null;
      const w = creatureList.get(id).walker, b = new THREE.Box3().setFromObject(w.body.root);
      w.place(w.x + X + 22 - b.max.x, Y, w.z, Math.PI / 2);
      Object.assign(bigShot.ids, { her: bigScene('put', ['body', X + 24.5]), fox: bigScene('put', ['fox', X + 26]), cerbear: bigScene('put', ['cerbear', X + 28.5]) });
      const tall = b.max.y - b.min.y, left = X + 22 - (b.max.x - b.min.x), mid = (left + X + 29.5) / 2, back = Math.min(32, Math.max((X + 29.5 - left) * 0.62, tall * 1.4));
      ragShot.cam = [new THREE.Vector3(mid, Y + tall * 0.45 + 1, Z + 0.5 - back), new THREE.Vector3(mid, Y + tall * 0.4, Z + 0.5)];
    } else {
      const kind = String(arg || 'crystalRex');
      bigShot.ids = { her: bigScene('put', ['body', X + 19.5]), fox: bigScene('put', ['fox', X + 18.2]), cerbear: bigScene('put', ['cerbear', X + 15.6]), [kind]: bigScene('put', [kind, X + 4.5, -1.5]) };
      bigScene('view');
    }
    if (Object.values(bigShot.ids).some(id => id == null)) return null;
    document.body.classList.add('filming'); bigScene('side');
    const size = id => { const b = new THREE.Box3().setFromObject(creatureList.get(id).walker.body.root); return [b.max.x - b.min.x, b.max.y - b.min.y, b.max.z - b.min.z].map(v => +v.toFixed(2)); };
    return Object.fromEntries(Object.entries(bigShot.ids).map(([k, id]) => [k, size(id)]));
  }
  if (!s) return null;
  if (what === 'put') return put(arg[0], arg[1], Math.PI / 2, arg[2]);
  const face = H => { for (const id of Object.values(bigShot.ids)) { const w = creatureList.get(id).walker; w.place(w.x, w.y, w.z, H); placer.creatureStep(id, 0); } return true; };
  // The row's camera: as near as takes in the beast and her beside it, low enough to see the world past them.
  if (what === 'view') { ragShot.cam = [new THREE.Vector3(s.X + 10, s.Y + 3.4, s.Z - 14), new THREE.Vector3(s.X + 10, s.Y + 3.2, s.Z + 0.5)]; return true; }
  if (what === 'side') return face(Math.PI / 2);
  if (what === 'three') return face(Math.PI * 3 / 4);
  if (what === 'stage') { gone(); bigShot.one = put(String(arg), s.X + 2, Math.PI / 2); if (bigShot.one == null) return null; bigScene('cam'); return { kind: String(arg) }; }
  // Wings folded (their rest), standing or spread, on every beast in the scene that has them.
  if (what === 'wings') {
    for (const id of [...Object.values(bigShot.ids), bigShot.one]) {
      const one = id != null && creatureList.get(id); if (!one) continue;
      const w = one.walker, all = w.poses || {}, set = all[String(arg)];
      for (const p of Object.values(all)) for (const j of Object.keys(p)) w.body.turn(j);
      if (set) for (const [j, v] of Object.entries(set)) w.body.turn(j, ...v);
    }
    return true;
  }
  // Each beast's size as it stands now (across, tall, deep), to measure a pose.
  if (what === 'size') {
    const all = Object.assign({}, bigShot.ids, bigShot.one != null ? { one: bigShot.one } : {});
    return Object.fromEntries(Object.entries(all).map(([k, id]) => { const b = new THREE.Box3().setFromObject(creatureList.get(id).walker.body.root); return [k, [b.max.x - b.min.x, b.max.y - b.min.y, b.max.z - b.min.z].map(v => +v.toFixed(2))]; }));
  }
  const c = bigShot.one != null ? creatureList.get(bigShot.one) : null;
  if (what === 'clear') {
    gone(); for (const [x, y, z, b] of s.was) world.set(x, y, z, b, 'test');
    for (const k of s.pieces) { const [cx, cy, cz] = k.split(',').map(Number); meshChunk(cx, cy, cz); }
    bigShot.site = ragShot.cam = null; document.body.classList.remove('filming'); drawMap();
    return true;
  }
  // Every beast in the scene turned to face a way in degrees, 180 toward the camera (spread wings seen across).
  if (what === 'turn') { for (const id of [...Object.values(bigShot.ids), bigShot.one]) { const one = id != null && creatureList.get(id); if (one) { one.walker.place(one.walker.x, one.walker.y, one.walker.z, (Number(arg) || 0) * Math.PI / 180); placer.creatureStep(id, 0); } } return true; }
  // The camera raised by some blocks, still aimed where it was (wings seen from above their line).
  if (what === 'lift') { if (!ragShot.cam) return null; ragShot.cam[0].y += Number(arg) || 0; return true; }
  if (!c) return null;
  // The camera beside it, or 'high' behind and above it to see the tail swing, or a number of blocks away, three
  // quarters to its front (a close look at a small one).
  if (what === 'cam') {
    const x = c.walker.x, d = Number(arg);
    if (d > 0) { ragShot.cam = [new THREE.Vector3(x + d * 0.7, s.Y + d * 0.3 + 0.4, s.Z + 0.5 - d * 0.7), new THREE.Vector3(x, s.Y + d * 0.16 + 0.2, s.Z + 0.5)]; return true; }
    ragShot.cam = arg === 'high' ? [new THREE.Vector3(x - 9, s.Y + 11, s.Z + 0.5), new THREE.Vector3(x + 0.5, s.Y + 2, s.Z + 0.5)] : [new THREE.Vector3(x + 0.5, s.Y + 4.0, s.Z - 11.5), new THREE.Vector3(x + 0.5, s.Y + 3.7, s.Z + 0.5)];
    return true;
  }
  if (what === 'walk') { c.walker.go(Math.PI / 2, 1); placer.creatureStep(bigShot.one, Number(arg) || 0.25); bigScene('cam'); return { x: +c.walker.x.toFixed(2) }; }
  if (what === 'play') { c.walker.halt(); placer.creatureStep(bigShot.one, 0.4); return { layer: placer.playClip(bigShot.one, String(arg), 1) }; }
  if (what === 'step') { placer.creatureStep(bigShot.one, Number(arg) || 0.2); return true; }
  return null;
}
placer.bigScene = (what, arg) => bigScene(String(what), arg);

// Sides by kind: her own figure is an ally; the rest are neutral until their sides are set.
const creatureSides = { body: 'ally' };

// Each creature's share of itself not hidden by blocks or other creatures, from flat-coloured renders at a quarter of
// the canvas: all of them, then each alone. Every material, visibility, background and fog is put back.
function seenShares() {
  const w = Math.max(1, Math.round(renderer.domElement.width / 4)), h = Math.max(1, Math.round(renderer.domElement.height / 4));
  const target = new THREE.WebGLRenderTarget(w, h), pixels = new Uint8Array(w * h * 4), ids = [...creatureList.keys()], owner = new Map(), kept = [];
  const black = new THREE.MeshBasicMaterial({ color: 0x000000, fog: false, toneMapped: false });
  const marks = ids.map((id, i) => { const m = new THREE.MeshBasicMaterial({ fog: false, toneMapped: false }); m.color.setRGB((i + 1) / 255, 0, 0, THREE.LinearSRGBColorSpace); return m; });
  ids.forEach((id, i) => creatureList.get(id).walker.body.root.traverse(o => { if (o.material) owner.set(o, i); }));
  // Leaves and plants keep their cut-outs, so what shows through them counts as seen.
  const cutouts = new Map(), blackOf = m => {
    if (!m || !(m.alphaTest > 0) || !m.map) return black;
    if (!cutouts.has(m)) cutouts.set(m, new THREE.MeshBasicMaterial({ color: 0x000000, fog: false, toneMapped: false, map: m.map, alphaTest: m.alphaTest, side: m.side }));
    return cutouts.get(m);
  };
  const swap = (o, m) => Array.isArray(o.material) ? o.material.map(() => m) : m;
  const darken = o => Array.isArray(o.material) ? o.material.map(blackOf) : blackOf(o.material);
  const bg = scene.background, fog = scene.fog;
  const count = () => {
    renderer.setRenderTarget(target); renderer.render(scene, camera); renderer.readRenderTargetPixels(target, 0, 0, w, h, pixels); renderer.setRenderTarget(null);
    const n = new Array(ids.length).fill(0);
    for (let p = 0; p < pixels.length; p += 4) if (pixels[p] && pixels[p] <= ids.length) n[pixels[p] - 1]++;
    return n;
  };
  try {
    scene.traverse(o => { if (!o.material) return; kept.push([o, o.material, o.visible]); const i = owner.get(o); if (i !== undefined) o.material = swap(o, marks[i]); else if (o.isMesh) o.material = darken(o); else o.visible = false; });
    scene.background = new THREE.Color(0, 0, 0); scene.fog = null;
    camera.updateMatrixWorld();
    const all = count(), out = {};
    ids.forEach((id, i) => {
      const hidden = [];
      for (const [o] of kept) if (owner.get(o) !== i && o.visible) { hidden.push(o); o.visible = false; }
      const alone = count()[i];
      for (const o of hidden) o.visible = true;
      out[id] = alone ? Math.min(1, +(all[i] / alone).toFixed(3)) : 0;
    });
    return out;
  } finally {
    for (const [o, m, v] of kept) { o.material = m; o.visible = v; }
    scene.background = bg; scene.fog = fog;
    target.dispose(); black.dispose(); for (const m of marks) m.dispose(); for (const m of cutouts.values()) m.dispose();
  }
}

// For the label writer: you stand at a spot facing a way, and kinds are put at the places given, held still or left to
// wander. 'hold' stops them where they are; 'gone' takes them away; 'world' starts a new world from a seed.
const labelShot = { ids: [] };
placer.labelScene = (what, arg) => {
  if (what === 'gone') { for (const id of labelShot.ids) placer.creatureGone(id); labelShot.ids = []; return true; }
  if (what === 'hold') { for (const id of labelShot.ids) { const c = creatureList.get(id); if (c) c.held = true; } return true; }
  if (what === 'world') { placer.labelScene('gone'); return placer.load({ seed: Number(arg) }); }
  if (what !== 'put' || !arg || !Array.isArray(arg.stand) || !Array.isArray(arg.put)) return null;
  placer.labelScene('gone');
  const [x, z, turn, look] = arg.stand;
  if (!placer.stand(x, z, turn, look)) return null;
  labelShot.ids = arg.put.map(([kind, px, pz, heading]) => placer.creature(String(kind), px, pz, heading, !arg.wander)).filter(id => id != null);
  return labelShot.ids.length;
};

// For the eyes check: each creature's outline on screen from its drawn vertices, in screen pixels from the canvas's
// corner, with where it stands; with seen, its share not hidden too. Read-only; nothing moves.
placer.seenBoxes = opts => {
  const r = renderer.domElement.getBoundingClientRect(), dpr = window.devicePixelRatio || 1, w = r.width * dpr, h = r.height * dpr, v = new THREE.Vector3(), out = [];
  const shares = opts && opts.seen ? seenShares() : null;
  camera.updateMatrixWorld();
  for (const [id, c] of creatureList) {
    const root = c.walker.body.root;
    root.updateMatrixWorld(true);
    let x1 = Infinity, y1 = Infinity, x2 = -Infinity, y2 = -Infinity, behind = false;
    root.traverse(o => {
      if (!o.isMesh || !o.visible || !o.geometry || !o.geometry.attributes.position) return;
      for (let i = 0, n = o.geometry.attributes.position.count; i < n; i++) {
        if (o.isSkinnedMesh) o.getVertexPosition(i, v); else v.fromBufferAttribute(o.geometry.attributes.position, i);
        v.applyMatrix4(o.matrixWorld).project(camera);
        if (v.z > 1) { behind = true; continue; }
        const sx = (v.x + 1) / 2 * w, sy = (1 - v.y) / 2 * h;
        x1 = Math.min(x1, sx); x2 = Math.max(x2, sx); y1 = Math.min(y1, sy); y2 = Math.max(y2, sy);
      }
    });
    if (behind || x1 === Infinity || x2 < 0 || y2 < 0 || x1 > w || y1 > h) continue;
    out.push({ id, kind: c.walker.kind, side: creatureSides[c.walker.kind] || 'neutral', x: +c.walker.x.toFixed(2), z: +c.walker.z.toFixed(2), x1: Math.max(0, x1), y1: Math.max(0, y1), x2: Math.min(w, x2), y2: Math.min(h, y2), cut: x1 < 0 || y1 < 0 || x2 > w || y2 > h, seen: shares ? shares[id] : undefined });
  }
  return { width: Math.round(w), height: Math.round(h), left: Math.round(r.left * dpr), top: Math.round(r.top * dpr), dpr, boxes: out };
};

// The named states pictures (Medium 20): on a cleared floor, the curtains Closed, Half and Open; a door beside its
// panel, pressed to 40 percent open; a gate whose leaves and side door each open by the part clicked, and the Use card
// on a click on its post. Seen from the front; pieces stepped by hand.
const stateShot = { site: null, ids: {} };
function stateScene(what) {
  const s = stateShot.site, ids = stateShot.ids, run = n => { for (let i = 0; i < n; i++) pieceTick(0.1); };
  const cam = (x, y, tx, ty, d) => { ragShot.cam = [new THREE.Vector3(s.X + x, s.Y + y, s.Z - d), new THREE.Vector3(s.X + tx, s.Y + ty, s.Z + 0.5)]; return true; };
  const gone = () => { for (const id of Object.values(stateShot.ids)) { const r = pieceList.get(id); if (r) { for (const k of r.keys) { const c = k.split(',').map(Number); world.set(...c, AIR, 'test'); if (world.bits.has(k)) world.fill(...c, null, 'test'); meshBits(k); } pieceForget(r); } } stateShot.ids = {}; };
  if (what === 'build') {
    if (ragShot.site) ragScene('clear'); if (s) stateScene('clear');
    const t = stateShot.site = ragSite(Math.floor(player.pos.x) + 4, Math.floor(player.pos.y), Math.floor(player.pos.z));
    for (let x = t.X - 1; x <= t.X + 12; x++) for (let z = t.Z - 7; z <= t.Z + 3; z++) { world.set(x, t.Y - 1, z, blocks.byName.stone.id, 'test'); for (let y = t.Y; y <= t.Y + 4; y++) world.set(x, y, z, AIR, 'test'); }
    for (const k of t.pieces) { const [cx, cy, cz] = k.split(',').map(Number); meshChunk(cx, cy, cz); }
    const bps = placer.stateSamples();
    stateShot.ids = { curtains: placer.piece(bps.Curtains, t.X, t.Y, t.Z, 0), door: placer.piece(bps.Door, t.X + 7, t.Y, t.Z, 0), panel: placer.piece(bps.Panel, t.X + 10, t.Y, t.Z, 0) };
    if (Object.values(stateShot.ids).some(id => id == null)) return null;
    const g = graphLib.get('Panel'); g.pages[0].nodes.find(n => n.type === 'setamount').set.piece = pieceList.get(stateShot.ids.door).ref; writeFile('graphs', safeName(g.name), g);
    document.body.classList.add('filming'); stateShot.site = t; return stateScene('curtains') && { door: pieceList.get(stateShot.ids.door).ref };
  }
  if (!s) return null;
  if (what === 'curtains') return cam(3, 1.7, 3, 1.15, 5.2);
  if (what === 'Half' || what === 'Open' || what === 'Closed') { const ok = placer.pieceState(ids.curtains, what); run(2); return ok && { pose: pieceList.get(ids.curtains).pose }; }
  if (what === 'door') return cam(9.1, 1.7, 9.1, 1.1, 4.6);
  if (what === 'press') { placer.interact(s.X + 10, s.Y + 1, s.Z, 'player'); run(12); return { pose: pieceList.get(ids.door).pose }; }
  if (what === 'gate') {
    gone(); const id = placer.piece(placer.stateSamples().Gate, s.X + 2, s.Y, s.Z, 0); if (id == null) return null;
    stateShot.ids = { gate: id }; return cam(5, 2.2, 5, 1.4, 6.4);
  }
  if (what === 'reset') {
    const r = pieceList.get(ids.gate); if (!r) return null;
    for (const [j, c] of [['side door', 'shut door'], ['left leaf', 'shut gate']]) if ((r.pose[j] || [0, 0, 0])[1]) { placer.piecePlay(ids.gate, c); run(14); }
    r.useNext = {}; return { pose: r.pose };
  }
  const at = { small: [5, 0], leaf: [3, 1], post: [2, 1] }[what];
  if (at) { placer.interact(s.X + at[0], s.Y + at[1], s.Z, 'player'); run(12); return { pose: pieceList.get(ids.gate).pose, card: placer.useCard() }; }
  if (what === 'cardoff') { useCardOpen(null); return true; }
  // The console pictures: the site widened, the console at the front left beside the curtains, door and gate it works;
  // its buttons held in, let go, pressed; seen whole, near, and side on at its 2mc button; then the oven right clicked.
  const [verb, arg] = what.split(':'), con = pieceList.get(ids.console);
  const at3 = (px, py, pz, tx, ty, tz) => { ragShot.cam = [new THREE.Vector3(s.X + px, s.Y + py, s.Z + pz), new THREE.Vector3(s.X + tx, s.Y + ty, s.Z + tz)]; return true; };
  const poses = () => ({ curtains: pieceList.has(ids.curtains) ? pieceList.get(ids.curtains).state || '' : '', door: pieceList.has(ids.door) ? JSON.stringify(pieceList.get(ids.door).pose) : '', gate: pieceList.has(ids.gate) ? JSON.stringify(pieceList.get(ids.gate).pose) : '' });
  if (what === 'console') {
    gone(); useCardOpen(null); const stone = blocks.byName.stone.id;
    for (let x = s.X - 1; x <= s.X + 19; x++) for (let z = s.Z - 13; z <= s.Z + 3; z++) for (let y = s.Y - 1; y <= s.Y + 5; y++) {
      if (x <= s.X + 12 && z >= s.Z - 7) continue;
      s.was.push([x, y, z, world.get(x, y, z)]); world.set(x, y, z, y === s.Y - 1 ? stone : AIR, 'test'); s.pieces.add(Math.floor(x / CHUNK) + ',' + Math.floor(y / CHUNK) + ',' + Math.floor(z / CHUNK));
    }
    for (const k of s.pieces) { const [cx, cy, cz] = k.split(',').map(Number); meshChunk(cx, cy, cz); }
    const bps = placer.stateSamples();
    stateShot.ids = { curtains: placer.piece(bps.Curtains, s.X + 2, s.Y, s.Z, 0), door: placer.piece(bps.Door, s.X + 9, s.Y, s.Z, 0), gate: placer.piece(bps.Gate, s.X + 13, s.Y, s.Z, 0), console: placer.piece(bps.Console, s.X - 1, s.Y, s.Z - 2, 0) };
    if (Object.values(stateShot.ids).some(id => id == null)) return null;
    const g = graphLib.get('Console'), ref = k => pieceList.get(stateShot.ids[k]).ref, to = { 'Curtains 1': ref('curtains'), 'Door 1': ref('door'), 'Gate 1': ref('gate') };
    for (const n of g.pages[0].nodes) if (to[n.set.piece]) n.set.piece = to[n.set.piece];
    writeFile('graphs', safeName(g.name), g);
    return stateScene('wide') && to;
  }
  // Side on in the plane of the panel face, the buttons behind the 2mc one cut away (their caps in front of the face).
  const cut = on => { renderer.localClippingEnabled = on; bitMat.clippingPlanes = on ? [new THREE.Plane(new THREE.Vector3(1, 0, 0), -(s.X + 0.99)), new THREE.Plane(new THREE.Vector3(0, 0, 1), -(s.Z - 1.876))] : null; bitMat.clipIntersection = true; bitMat.needsUpdate = true; return true; };
  if (what === 'wide') return cut(false) && at3(8.5, 3.4, -10, 8.5, 1.1, 0);
  if (what === 'near') return cut(false) && at3(0.5, 1.9, -4.8, 0.5, 1.4, -2);
  if (what === 'angle') return cut(false) && at3(2.6, 2.7, -4.0, 0.8, 1.5, -2);
  if (what === 'side') return cut(true) && at3(3.4, 1.5, -1.875, 1.5, 1.5, -1.875);
  if ((verb === 'hold' || verb === 'press') && con) {
    const i = con.zones.findIndex((z, k) => zoneName(z, k) === arg); if (i < 0) return null;
    placer.interact(...pieceZoneCells(con, i)[0], 'player');
    if (verb === 'hold' && !con.zones[i].toggle) con.presses[i].t = 1e9;
    run(14); return Object.assign({ look: placer.pressOf(con.id, arg) }, poses());
  }
  if (what === 'release' && con) { for (const [i, p] of Object.entries(con.presses || {})) if (!con.zones[i].toggle && p.on) p.t = 0; run(1); return true; }
  if (what === 'oven') {
    cut(false); gone(); const id = placer.piece(placer.pieceSample('Oven', true), s.X + 3, s.Y, s.Z - 2, 0); if (id == null) return null;
    stateShot.ids = { oven: id }; return at3(6.8, 2.4, 1.6, 3.5, 0.9, -1) && { pose: pieceList.get(id).pose };
  }
  // Two ovens side by side for the Editor's controller picture, shut; then both doors opened.
  if (what === 'ovens2') {
    cut(false); gone(); useCardOpen(null); const o = placer.pieceSample('Oven', true);
    const a = placer.piece(o, s.X + 2, s.Y, s.Z - 2, 0), b = placer.piece(o, s.X + 5, s.Y, s.Z - 2, 0); if (a == null || b == null) return null;
    stateShot.ids = { oven: a, oven2: b }; return at3(8.2, 2.6, 2.6, 4, 0.9, -1.6) && { ovens: [a, b] };
  }
  if (what === 'ovens2open') {
    for (const id of [ids.oven, ids.oven2]) { const r = pieceList.get(id), i = r ? r.zones.findIndex(z => z.name === 'Door') : -1; if (i < 0) return null; placer.use(...pieceZoneCells(r, i)[0], null); }
    run(12); return { poses: [ids.oven, ids.oven2].map(id => pieceList.get(id).pose) };
  }
  if (what === 'ovenuse') {
    const r = pieceList.get(ids.oven), i = r ? r.zones.findIndex(z => z.name === 'Door') : -1; if (i < 0) return null;
    placer.use(...pieceZoneCells(r, i)[0], null); run(12); return { pose: r.pose, pressed: !!(r.presses && r.presses[i]) };
  }
  if (what.startsWith('ed')) return editorShot(what, at3, gone, run);
  if (what === 'clear') { gone(); useCardOpen(null); linkCardOpen(null); itemMenuOpen(null); if (blueprinting.on) blueprinting.close(); if (state.handItem === EDITOR) handHold(null); entities.from = null; renderer.localClippingEnabled = false; bitMat.clippingPlanes = null; bitMat.needsUpdate = true; ragSiteGone(s); stateShot.site = ragShot.cam = null; document.body.classList.remove('filming'); drawMap(); return true; }
  return null;
}
placer.stateScene = what => stateScene(String(what));
// The Editor pictures (1972 to 1975), on the named states site: two ovens and a console with the Editor in hand; an
// oven's graph held and named, its name over it, a connection made, its Connected list, the console opening both.
function editorShot(what, at3, gone, run) {
  const s = stateShot.site, ids = stateShot.ids, A = pieceList.get(ids.oven), B = pieceList.get(ids.oven2), K = pieceList.get(ids.con);
  const bq = q => document.querySelector('#bpw [data-a="' + q + '"]'), opened = r => r && JSON.stringify(r.pose);
  if (what === 'edsite') {
    gone(); useCardOpen(null); const o = placer.pieceSample('Oven', true), c = placer.stateSamples().Console;
    const a = placer.piece(o, s.X + 1, s.Y, s.Z - 2, 0), b = placer.piece(o, s.X + 4, s.Y, s.Z - 2, 0), k = placer.piece(c, s.X + 8, s.Y, s.Z - 2, 2);
    if (a == null || b == null || k == null) return null;
    stateShot.ids = { oven: a, oven2: b, con: k }; handHold('editor'); entities.from = null;
    return { refs: [a, b, k].map(id => pieceList.get(id).refId) };
  }
  if (!A || !B || !K) return null;
  if (what === 'edhand') return at3(3.6, 2.2, 1.9, 1.5, 1.0, -1.2) && { hand: editorInHand() };
  if (what === 'edheld') { editorOpen(A); bq('hname').value = 'Kitchen oven'; blueprinting.st.view = { x: 20, y: 10, z: 0.7 }; blueprinting.draw(); return { held: !!blueprinting.held }; }
  if (what === 'edsaved') { bq('hsave').click(); blueprinting.close(); return at3(3.6, 2.2, 2.6, 1.5, 1.3, -1.2) && { label: A.label }; }
  if (what === 'ednew') { editorOpen(A); blueprinting.st.view = { x: 20, y: 10, z: 0.7 }; blueprinting.draw(); bq('hlink').classList.add('on'); return { held: !!blueprinting.held }; }
  if (what === 'edcard') { bq('hlink').classList.remove('on'); bq('hlink').click(); B.label = 'Back oven'; at3(6.4, 2.2, 1.9, 4.5, 1.0, -1.2); return { card: linkCardOpen(B) }; }
  if (what === 'edmenu') {
    linkCard.el.querySelector('[data-link]').click(); K.label = 'Kitchen panel'; linkMake(A, K); itemMenuOpen(A); itemMenu.root.querySelector('.cv').scrollTop = 9999;
    return { links: A.links.slice(), menu: itemMenuShown() };
  }
  if (what === 'edcon') {
    itemMenuOpen(null); K.zones[0].name = 'Ovens on'; K.graph = controllerGraph('Console', K.kind, 'Ovens on'); K.brain = null; pieceBrain(K); linkMake(K, B);
    return at3(9.5, 2.0, 2.4, 9.5, 1.4, -1.5) && { links: K.links.slice() };
  }
  if (what === 'edcongraph') { editorOpen(K); blueprinting.st.view = { x: 20, y: 10, z: 1 }; blueprinting.st.sel = 4; blueprinting.draw(); return { held: !!blueprinting.held }; }
  if (what === 'edbefore') { blueprinting.close(); return at3(4.0, 2.6, 4.2, 3.0, 1.2, -1.6) && { poses: [opened(A), opened(B)] }; }
  if (what === 'edafter') { placer.interact(...pieceZoneCells(K, 0)[0], 'player'); run(14); return { poses: [opened(A), opened(B)] }; }
  // Exposing (841): nothing exposed, the plain menu with no Door card; the Branch's i dot in the held graph; the
  // toggle it gives, reading Open while shut; the door's Min and Max exposed beside it.
  const doorMenu = () => { blueprinting.close(); handHold(null); itemMenuOpen(A); return { heads: [...itemMenu.root.querySelectorAll('.ph b')].map(h => h.textContent), shows: [...itemMenu.root.querySelectorAll('[data-xn],[data-jx]')].map(x => x.textContent || x.value) }; };
  if (what === 'edexp0') return doorMenu();
  if (what === 'edexpdot') {
    itemMenuOpen(null); editorOpen(A); blueprinting.st.view = { x: 20, y: 10, z: 1 }; blueprinting.draw();
    const d = document.querySelector('#bpw .nd[data-id="4"] [data-exp="kind"]'); if (d) d.click(); return { dot: !!document.querySelector('#bpw .nd[data-id="4"] .xd.on') };
  }
  if (what === 'edexptoggle') { bq('hsave').click(); itemMenuClip(A, 'close'); run(14); return doorMenu(); }
  if (what === 'edexpminmax') { A.joints[0].exp = ['min', 'max']; itemMenuDraw(); return doorMenu(); }
  if (what === 'edplay') {
    itemMenuOpen(null); blueprinting.close(); editorOpen(A); const ps = blueprinting.st.graph.pages[0].nodes.filter(n => n.type === 'play');
    if (ps[0]) ps[0].set.parts = ['door']; blueprinting.st.view = { x: -380, y: 10, z: 1 }; blueprinting.draw(); return { held: !!blueprinting.held, play: ps.length };
  }
  if (what === 'edplayfox') {
    const g = newGraph('Fox', 'fox'), id = newId(g); g.pages[0].nodes.push({ id, type: 'play', x: 330, y: 60, set: { clip: 'walk', layer: 0, parts: ['Left leg', 'Right leg'] } }, { id: id + 1, type: 'play', x: 330, y: 400, set: { clip: 'walk', layer: 1 } });
    g.pages[0].wires.push({ from: [1, ''], to: [id, ''] });
    blueprinting.hold(g, { name: '', html: 'Fox', save() {}, link() {} }); blueprinting.st.view = { x: 20, y: 10, z: 1 }; blueprinting.draw(); return { held: !!blueprinting.held };
  }
  if (what === 'edplain') { itemMenuOpen(null); blueprinting.close(); blueprinting.open('Oven'); blueprinting.st.view = { x: 20, y: 10, z: 0.7 }; blueprinting.draw(); return { on: blueprinting.on, held: !!blueprinting.held }; }
  return null;
}
// The Medium 22 pictures, on a dark floor taken as ground: water down three steps and along a trench, seen from above
// with each cell's level; sand dropped from the air. Water and falls held still.
const flowShot = { site: null, labels: [] };
// A name drawn over a cell for the pictures, in front of everything; null takes them all away.
function flowLabels(text, x, y, z) {
  if (text == null) { for (const l of flowShot.labels) { scene.remove(l); l.material.map.dispose(); l.material.dispose(); } flowShot.labels = []; return; }
  const c = document.createElement('canvas'); c.width = c.height = 64; const g = c.getContext('2d');
  g.font = 'bold 44px Segoe UI, sans-serif'; g.textAlign = 'center'; g.textBaseline = 'middle'; g.lineWidth = 7; g.strokeStyle = '#101418'; g.fillStyle = '#ffffff';
  g.strokeText(text, 32, 34); g.fillText(text, 32, 34);
  const sp = new THREE.Sprite(new THREE.SpriteMaterial({ map: new THREE.CanvasTexture(c), depthTest: false }));
  sp.position.set(x, y, z); sp.scale.set(0.62, 0.62, 1); sp.renderOrder = 999; scene.add(sp); flowShot.labels.push(sp);
}
function flowScene(what, arg) {
  const s = flowShot.site, n = Number(arg) || 0, dark = blocks.byName.cobble.id, glass = blocks.byName.glass_clear.id;
  const cam = (px, py, pz, tx, ty, tz) => { const t = flowShot.site; ragShot.cam = [new THREE.Vector3(t.X + px, t.Y + py, t.Z + pz), new THREE.Vector3(t.X + tx, t.Y + ty, t.Z + tz)]; return true; };
  const ground = (x, y, z, b) => { world.set(x, y, z, b || dark, 'test'); world.built.delete(cellKey(x, y, z)); };
  if (what === 'build') {
    if (ragShot.site) ragScene('clear'); if (s) flowScene('clear');
    const t = flowShot.site = ragSite(Math.floor(player.pos.x) + 4, Math.floor(player.pos.y), Math.floor(player.pos.z));
    for (let x = t.X - 1; x <= t.X + 12; x++) for (let z = t.Z - 7; z <= t.Z + 3; z++) { ground(x, t.Y - 1, z); for (let y = t.Y; y <= t.Y + 5; y++) world.set(x, y, z, AIR, 'test'); }
    // Room for the cameras in front of the site and over it, put back with the site.
    for (let x = t.X - 1; x <= t.X + 12; x++) for (let z = t.Z - 12; z <= t.Z + 3; z++) for (let y = t.Y - 1; y <= t.Y + 10; y++) {
      if (z >= t.Z - 7 && y <= t.Y + 5) continue;
      t.was.push([x, y, z, world.get(x, y, z)]); world.set(x, y, z, y === t.Y - 1 ? dark : AIR, 'test'); world.built.delete(cellKey(x, y, z));
      t.pieces.add(Math.floor(x / CHUNK) + ',' + Math.floor(y / CHUNK) + ',' + Math.floor(z / CHUNK));
    }
    // Three steps down to the floor, walls each side a block over the water (glass at the front), a back wall.
    const top = x => (x === t.X ? t.Y + 2 : x === t.X + 1 ? t.Y + 1 : x === t.X + 2 ? t.Y : t.Y - 1);
    for (let x = t.X; x <= t.X + 11; x++) { for (let y = t.Y; y <= top(x); y++) ground(x, y, t.Z); for (let y = t.Y; y <= top(x) + 1; y++) { ground(x, y, t.Z + 1); ground(x, y, t.Z - 1, glass); } }
    for (let y = t.Y; y <= t.Y + 3; y++) ground(t.X - 1, y, t.Z); ground(t.X + 12, t.Y, t.Z);
    for (const k of t.pieces) { const [cx, cy, cz] = k.split(',').map(Number); meshChunk(cx, cy, cz); }
    fall.hold = waterSim.hold = true; fall.queue.length = 0; waterSim.due.clear();
    document.body.classList.add('filming');
    return cam(5.5, 6.5, -7, 5.5, 0.5, 0);
  }
  if (!s) return null;
  if (what === 'source') { placer.place(s.X, s.Y + 3, s.Z, 'water', 'you'); return true; }
  // From above, each column's top water cell named: S the source, 1 to 7 its level, F falling.
  if (what === 'top') {
    flowLabels(null);
    for (let x = s.X; x <= s.X + 11; x++) for (let y = s.Y + 4; y >= s.Y - 1; y--) {
      const L = levelAt(x, y, s.Z); if (L == null) continue;
      flowLabels(L === 0 ? 'S' : L === 8 ? 'F' : String(L), x + 0.5, y + 1.15, s.Z + 0.5); break;
    }
    return cam(5.5, 10, -2.2, 5.5, 0, 0.2);
  }
  if (what === 'flow') { let c = 0; for (let i = 0; i < n; i++) c += waterTick(); return { changed: c, wet: [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10].map(d => levelAt(s.X + d, s.Y + (d < 3 ? 3 - d : 0), s.Z)) }; }
  if (what === 'sand') { flowLabels(null); for (let k = 0; k < 3; k++) placer.place(s.X + 9, s.Y + 3 + k, s.Z - 4, ['sand', 'redsand', 'gravel_dirt'][k], 'you'); fallStep(0); return cam(7.5, 2.6, -10, 7.5, 1.8, -4); }
  if (what === 'drop') { for (let i = 0; i < n; i++) fallStep(1 / 30); return { falling: fall.bodies.length }; }
  if (what === 'wide') return cam(6, 5.5, -11, 6, 0.8, -1.5);
  if (what === 'clear') {
    flowLabels(null); for (const b of [...fall.bodies]) scene.remove(b.obj); fall.bodies.length = 0; fall.queue.length = 0; waterSim.due.clear(); fall.hold = waterSim.hold = false;
    ragSiteGone(s); flowShot.site = ragShot.cam = null; document.body.classList.remove('filming'); drawMap(); return true;
  }
  return null;
}
placer.flowScene = (what, arg) => (what === 'ms' ? fall.ms + ' of ' + fall.testMs : flowScene(String(what), arg));
// The hits and locks pictures: the sample oven, its stone door locked for 3 hits, its graph saying so on Damaged when the lock
// breaks. Hit, broken, swung open from behind, shut from under; its open clip a Collider stopped by a stone, then
// pushing a fox aside. Seen side on; the swings stepped here.
const hitShot = { site: null, id: null, fox: null };
function hitScene(what) {
  const s = hitShot.site, id = hitShot.id, rec = id != null ? pieceList.get(id) : null;
  const behind = s && [s.X + 6.5, s.Y + 1.5, s.Z - 2], under = s && [s.X + 6.5, s.Y - 1, s.Z + 1.5], see = () => ({ pose: rec ? JSON.stringify(rec.pose) : '', lock: placer.lockOf(id, 'door') });
  if (what === 'build') {
    if (ragShot.site) ragScene('clear'); if (s) hitScene('clear');
    const t = hitShot.site = ragSite(Math.floor(player.pos.x) + 4, Math.floor(player.pos.y), Math.floor(player.pos.z));
    for (let x = t.X + 5; x <= t.X + 8; x++) for (let z = t.Z - 1; z <= t.Z + 3; z++) world.set(x, t.Y - 1, z, blocks.byName.stone.id, 'test');
    for (const k of t.pieces) { const [cx, cy, cz] = k.split(',').map(Number); meshChunk(cx, cy, cz); }
    const bp = placer.pieceSample('Oven', true), g = graphLib.get(bp.name);
    if (g && !g.pages[0].nodes.some(n => n.type === 'damaged')) {
      g.pages[0].nodes.push({ id: 40, type: 'damaged', x: 30, y: 800, set: {} }, { id: 42, type: 'branch', x: 330, y: 800, set: {} }, { id: 41, type: 'say', x: 600, y: 800, set: { text: 'My lock broke!' } });
      g.pages[0].wires.push({ from: [40, ''], to: [42, ''] }, { from: [40, 'lock broken'], to: [42, 'if'] }, { from: [42, 'true'], to: [41, ''] });
    }
    if (g) writeFile('graphs', safeName(g.name), g);
    const nid = placer.piece(bp, t.X + 6, t.Y, t.Z, 0); if (nid == null) return null;
    hitShot.id = nid; placer.lockJoint(nid, 'door', 1.5);
    ragShot.cam = [new THREE.Vector3(t.X + 9.8, t.Y + 2.4, t.Z + 3.6), new THREE.Vector3(t.X + 6.5, t.Y + 0.9, t.Z + 1)];
    document.body.classList.add('filming');
    return { id: nid, lock: placer.lockOf(nid, 'door') };
  }
  if (!rec) return null;
  if (what === 'hit') return Object.assign({ did: placer.hitJoint(id, 'door', behind, 1).did }, see());
  if (what === 'under') return Object.assign({ did: placer.hitJoint(id, 'door', under, 1).did }, see());
  if (what === 'half' || what === 'settle') { for (let i = 0; i < (what === 'half' ? 3 : 14); i++) pieceTick(0.05); return see(); }
  if (what === 'stone') { world.set(s.X + 6, s.Y, s.Z + 1, blocks.byName.stone.id, 'test'); remesh(s.X + 6, s.Y, s.Z + 1); return see(); }
  if (what === 'collider') { clipsOf(rec.kind).find(c => c.name === 'open').collider = true; return Object.assign({ played: placer.piecePlay(id, 'open') }, see()); }
  if (what === 'fox') {
    world.set(s.X + 6, s.Y, s.Z + 1, AIR, 'test'); remesh(s.X + 6, s.Y, s.Z + 1);
    hitShot.fox = placer.creature('fox', s.X + 8.5, s.Z - 3.5, 90, true); if (hitShot.fox == null) return null;
    creatureList.get(hitShot.fox).walker.place(s.X + 6.5, s.Y, s.Z + 1.5, Math.PI / 2);
    ragShot.cam = [new THREE.Vector3(s.X + 9.6, s.Y + 2.0, s.Z + 4.4), new THREE.Vector3(s.X + 6.5, s.Y + 0.6, s.Z + 1.5)];
    return see();
  }
  if (what === 'foxwhere') { const w = creatureList.get(hitShot.fox).walker; return { x: w.x, z: w.z, cell: [Math.floor(w.x), Math.floor(w.z)].join() }; }
  if (what === 'clear') {
    const oc = clipsOf(rec.kind).find(c => c.name === 'open'); if (oc) delete oc.collider;
    if (hitShot.fox != null) placer.creatureGone(hitShot.fox);
    for (const k of rec.keys) { const c = k.split(',').map(Number); world.set(...c, AIR, 'test'); if (world.bits.has(k)) world.fill(...c, null, 'test'); meshBits(k); }
    pieceForget(rec); ragSiteGone(s);
    hitShot.site = hitShot.id = hitShot.fox = ragShot.cam = null; document.body.classList.remove('filming'); drawMap();
    return true;
  }
  return null;
}
placer.hitScene = what => hitScene(String(what));
// Ragdolls, in the air out of the way: a fox killed on the deck tumbles off it and lies on the floor below; a spider
// knocked into the wall stays out of it, lies, gets up upright and walks; on and off by the call; the dead stay down.
// No point of any of them ever deep in a block, falling or lying.
function ragdollChecks() {
  const wrong = [], s = ragSite(Math.floor(player.pos.x) + 20, Math.floor(player.pos.y) + 40, Math.floor(player.pos.z));
  const fox = ragPut('fox', s.X + 3, s.Y + 1, s.Z), spider = ragPut('spider', s.X + 9.3, s.Y, s.Z), other = ragPut('chicken', s.X + 7, s.Y, s.Z + 2);
  const all = [fox, spider, other];
  if (all.some(id => id == null)) { for (const id of all) if (id != null) placer.creatureGone(id); ragSiteGone(s); return ['a fox, a spider and a chicken set down on the site']; }
  const c = id => creatureList.get(id), mid = id => { const ps = ragPoints(c(id)); return ps.reduce((a, p) => a.add(p), new THREE.Vector3()).divideScalar(ps.length); };
  let deepest = 0;
  const step = (ids, secs, done) => { for (let t = 0; t < secs && !(done && done()); t += 1 / 30) for (const id of ids) { placer.creatureStep(id, 1 / 30); if (c(id).rag && ragPoints(c(id)).some(p => ragDeep(p, 0.15))) deepest++; } };
  // Killed: down off the deck, still, dead, staying dead when told to get up.
  const was = mid(fox), got = placer.hurt(fox, 99, [s.X, s.Y + 1.5, s.Z], 'test');
  step([fox], 8, () => c(fox).rag.lying);
  const lay = mid(fox); placer.ragdoll(fox, false); step([fox], 1);
  if (!got || !got.dead || !c(fox).rag || !c(fox).rag.dead || !c(fox).rag.lying || !(lay.x > s.X + 5) || !(lay.y < was.y - 0.4) || !placer.creatureHealth(fox).dead)
    wrong.push('a fox killed on the deck tumbling off it and lying dead: ' + JSON.stringify([got, lay.x - s.X, was.y - s.Y, lay.y - s.Y]));
  // Knocked into the wall: out of it, down, then up upright on the floor with its health left, walking.
  const hit = placer.hurt(spider, 2, [s.X + 7, s.Y + 0.5, s.Z], 'test', 0), sp = c(spider); let downed = false, inWall = false;
  step([spider], 10, () => { if (sp.rag) downed = true; if (sp.rag && ragPoints(sp).some(p => p.x > s.X + 11.05 && p.y < s.Y + 3)) inWall = true; return downed && !sp.rag; });
  const up = new THREE.Vector3(0, 1, 0).applyQuaternion(sp.walker.body.root.quaternion);
  const rose = [sp.walker.x, sp.walker.z]; sp.walker.go(-Math.PI / 2, 1); step([spider], 2);
  if (!hit || !hit.knocked || hit.hp !== 2 || !downed || sp.rag || inWall || up.y < 0.99 || Math.abs(sp.walker.y - s.Y) > 0.01 || sp.anim.overrides.size || !(Math.hypot(sp.walker.x - rose[0], sp.walker.z - rose[1]) > 0.1))
    wrong.push('a spider knocked into the wall, kept out of it, getting up and walking on: ' + JSON.stringify([hit, downed, !!sp.rag, inWall, up.y.toFixed(3), sp.walker.y - s.Y, sp.walker.x - s.X]));
  // By the call: down for a while, then let go early; a harm under the knock only hurts.
  placer.ragdoll(other, 0); step([other], 1); const held = !!c(other).rag; placer.ragdoll(other, false); step([other], 1.5);
  const small = placer.hurt(other, 1, [s.X + 6, s.Y + 0.5, s.Z + 2], 'test', 0.99);
  if (!held || c(other).rag || !small || small.knocked || small.hp !== 2 || c(other).rag) wrong.push('a ragdoll by the call let go, and a small harm only hurting: ' + JSON.stringify([held, small]));
  // Hit chances (804): the empty hand 1 and tools by their own; each chance rising with the harm, knock under stagger
  // under flinch; a stagger pushes it back without knocking it down.
  const rising = [1, 2, 3, 4].every(n => HIT_CHANCE.knock(n) <= HIT_CHANCE.stagger(n) && HIT_CHANCE.stagger(n) <= HIT_CHANCE.flinch(n) && (n === 1 || HIT_CHANCE.knock(n) >= HIT_CHANCE.knock(n - 1)));
  c(other).walker.halt(); const at0 = [c(other).walker.x, c(other).walker.z], stag = placer.hurt(other, 1, [c(other).walker.x + 1, s.Y + 0.5, c(other).walker.z], 'test', 0.3); step([other], 0.6);
  const back = Math.hypot(c(other).walker.x - at0[0], c(other).walker.z - at0[1]);
  if (!rising || harmOf('') !== 1 || harmOf('axe') !== 3 || !stag || stag.took !== 'stagger' || stag.knocked || c(other).rag || back < 0.3)
    wrong.push('hit chances and a stagger pushing back: ' + JSON.stringify([rising, harmOf(''), stag, back]));
  if (deepest) wrong.push('a ragdoll point deep in a block on ' + deepest + ' steps');
  for (const id of all) placer.creatureGone(id);
  ragSiteGone(s);
  return wrong;
}
// The creature the player looks at, nearer than the block looked at.
const lookRay = new THREE.Raycaster();
// Her figure (or her picture) pointed at nearer than the block pointed at, within reach.
function herLooked() {
  if (!her.on) return false;
  lookRay.setFromCamera(new THREE.Vector2(0, 0), camera); lookRay.far = 5;
  const hit = pointAt(), wall = hit ? camera.position.distanceTo(new THREE.Vector3(hit.x + 0.5, hit.y + 0.5, hit.z + 0.5)) : Infinity;
  const h = lookRay.intersectObject(her.look === 'picture' ? herBoard : herBody.root, true).find(i => i.object.isMesh);
  return !!h && h.distance < wall;
}
// A creature whose looks can be changed: one that is not an enemy.
const lookStill = { id: null, held: false };
const lookable = id => { const c = creatureList.get(id); return !!c && (creatureSides[c.walker.kind] || 'neutral') !== 'enemy'; };
function creatureLooked() {
  lookRay.setFromCamera(new THREE.Vector2(0, 0), camera); lookRay.far = 5;
  const hit = pointAt(), wall = hit ? camera.position.distanceTo(new THREE.Vector3(hit.x + 0.5, hit.y + 0.5, hit.z + 0.5)) : Infinity;
  let best = null;
  for (const [id, c] of creatureList) { const h = lookRay.intersectObject(c.walker.body.root, true).find(i => i.object.isMesh); if (h && h.distance < wall && (!best || h.distance < best.d)) best = { id, d: h.distance }; }
  return best ? best.id : null;
}
// One creature's turn of dt seconds: its graph with the whole time, its walker and clips in parts of at most a quarter
// second, a set number at most, so a long turn neither jumps walls nor costs without end.
function creatureTurn(c, dt) {
  if (c.rag) {
    if (c.brain && !(c.rag.dead && c.rag.deadFor > RAG_THINK)) c.brain.tick(dt);
    ragTurn(c, dt); if (c.twin) twinOf(c);
    c.last = sim.time; c.lastStep = sim.steps; c.wake = false; c.from = null; return;
  }
  if (c.brain) c.brain.tick(dt);
  for (let left = dt, k = 0; left > 1e-9 && k < TURN_PARTS; k++) { const d = Math.min(left, TURN_PART); c.walker.step(d, depthAt, groundProbe); recoilStep(c, d); c.anim.step(d); left -= d; }
  if (c.anim.busy()) clipOn(c);
  if (c.twin) twinOf(c);
  c.last = sim.time; c.lastStep = sim.steps; c.wake = false;
}
// ---- Falling blocks and flowing water (Medium 22) ----
// Loose blocks (sand, grey and red sand, gravel) with nothing under them lifted out, dropped as one mesh on the world's
// step and written back where they land. Placed blocks never fall, whatever a break leaves them standing on.
const LOOSE = new Set(['sand', 'greysand', 'redsand', 'gravel_dirt']);
const FALL_G = 24, FALL_FAST = 40, FALL_MOST = 512, FALL_DEEP = 256;
const fall = { bodies: [], queue: [], hold: false, quiet: false };
const cellKey = (x, y, z) => x + ',' + y + ',' + z;
const isLoose = (x, y, z) => { const b = world.get(x, y, z); return b !== AIR && LOOSE.has(blocks.list[b].name) && !world.bits.has(cellKey(x, y, z)); };
// What a falling block passes through and lands over: air, water and plants, nothing of a jointed piece.
const fallOpen = (x, y, z) => { const k = cellKey(x, y, z), b = world.get(x, y, z), d = blocks.list[b]; return !world.bits.has(k) && !pieceAt.has(k) && (b === AIR || !!d.liquid || !!d.plant); };
// A column of loose blocks from a cell up, falling if the cell under it is open.
function looseFall(x, y, z) {
  if (!isLoose(x, y, z) || !fallOpen(x, y - 1, z)) return;
  const cells = []; for (let k = y; isLoose(x, k, z) && cells.length < FALL_MOST; k++) cells.push([x, k, z]);
  fallStart(cells);
}
// The chunks round some cells drawn again once, and the bits beside them; not while the checks run.
function remeshCells(cells) {
  if (fall.quiet) return;
  const ks = new Set();
  for (const [x, y, z] of cells) for (const [dx, dy, dz] of [[0, 0, 0], [1, 0, 0], [-1, 0, 0], [0, 1, 0], [0, -1, 0], [0, 0, 1], [0, 0, -1]]) {
    const a = x + dx, b = y + dy, c = z + dz; ks.add(Math.floor(a / CHUNK) + ',' + Math.floor(b / CHUNK) + ',' + Math.floor(c / CHUNK));
    meshBits(cellKey(a, b, c));
  }
  for (const k of ks) meshChunk(...k.split(',').map(Number));
  drawMap();
}
// A group's meshes as the world draws them, its lowest corner at the origin.
function fallMeshes(parts, size) {
  const at = new Map(), turned = new Map(), made = [];
  for (const p of parts) { const k = cellKey(...p.d); if (!p.g) at.set(k, p.b); if (p.f) turned.set(k, p.f); }
  const src = { get: (x, y, z) => at.get(cellKey(x, y, z)) || AIR, facing: (x, y, z) => turned.get(cellKey(x, y, z)) || 0, info: blocks.list, tile: tileOf, markers: false };
  for (let cy = 0; cy * CHUNK < size[1]; cy++) for (let cz = 0; cz * CHUNK < size[2]; cz++) for (let cx = 0; cx * CHUNK < size[0]; cx++) made.push(...partMeshes(meshCells(src, cx, cy, cz, CHUNK, true)));
  for (const p of parts) if (p.g) {
    const open = dd => { const n = src.get(p.d[0] + dd[0], p.d[1] + dd[1], p.d[2] + dd[2]), nd = blocks.list[n]; return n === AIR || !!(nd.liquid || nd.alpha || nd.plant || nd.cutout || nd.marker); };
    made.push(new THREE.Mesh(bitGeometry(p.g, ...p.d, open), bitMat));
  }
  return made;
}
// Cells lifted out of the world as one falling body.
function fallStart(cells) {
  if (!cells.length) return null;
  const lo = [0, 1, 2].map(a => Math.min(...cells.map(c => c[a]))), hi = [0, 1, 2].map(a => Math.max(...cells.map(c => c[a])));
  const parts = cells.map(([x, y, z]) => { const k = cellKey(x, y, z), g = world.bits.get(k); return { d: [x - lo[0], y - lo[1], z - lo[2]], b: world.get(x, y, z), f: world.facing.get(k) || 0, g: g ? g.slice() : null }; });
  for (const [x, y, z] of cells) world.fill(x, y, z, null, 'fall');
  remeshCells(cells);
  const obj = new THREE.Group(); for (const m of fallMeshes(parts, hi.map((v, a) => v - lo[a] + 1))) obj.add(m);
  obj.position.set(...lo); scene.add(obj);
  const has = new Set(parts.map(p => cellKey(...p.d)));
  const body = { parts, at: lo, drop: 0, v: 0, obj, bottoms: parts.filter(p => !has.has(cellKey(p.d[0], p.d[1] - 1, p.d[2]))) };
  fall.bodies.push(body);
  for (const [x, y, z] of cells) waterTouch(x, y, z);
  return body;
}
// A body written back into the world a whole number of cells down.
function fallLand(body, j) {
  const cells = [];
  for (const p of body.parts) {
    const x = body.at[0] + p.d[0], y = body.at[1] + p.d[1] - j, z = body.at[2] + p.d[2], k = cellKey(x, y, z);
    if (p.g) world.fill(x, y, z, p.g.slice(), 'fall'); else world.set(x, y, z, p.b, 'fall');
    if (p.f) world.facing.set(k, p.f);
    cells.push([x, y, z]);
  }
  scene.remove(body.obj); body.obj.traverse(m => { if (m.geometry) m.geometry.dispose(); });
  fall.bodies.splice(fall.bodies.indexOf(body), 1);
  remeshCells(cells);
  for (const [x, y, z] of cells) waterTouch(x, y, z);
  tell({ did: 'landed', cells: cells.length, at: cells[0], by: 'world' });
}
// What the world's changes leave to fall, then each body a step further down: faster as it goes, landing on the first
// cell that is not open under any of its lowest blocks.
function fallStep(dt) {
  while (fall.queue.length) {
    const q = fall.queue.shift();
    looseFall(q.x, q.kind === 'break' ? q.y + 1 : q.y, q.z);
  }
  for (const body of [...fall.bodies]) {
    body.v = Math.min(FALL_FAST, body.v + FALL_G * dt);
    const want = body.drop + body.v * dt;
    let land = null;
    for (let j = Math.floor(body.drop) + 1; j <= Math.ceil(want) && land == null; j++) {
      if (j > FALL_DEEP) { land = -1; break; }
      if (!body.bottoms.every(p => fallOpen(body.at[0] + p.d[0], body.at[1] + p.d[1] - j, body.at[2] + p.d[2]))) land = j - 1;
    }
    if (land === -1) { scene.remove(body.obj); fall.bodies.splice(fall.bodies.indexOf(body), 1); continue; }
    if (land != null) { fallLand(body, land); continue; }
    body.drop = want; body.obj.position.y = body.at[1] - body.drop;
  }
}
// A change the player, her or a creature made: what it leaves to fall waits for the next step; water beside it wakes.
function worldTouched(kind, x, y, z) {
  fall.queue.push({ kind, x, y, z });
  waterTouch(x, y, z);
}

// Water flowing: a source (water with no level) stays full; water runs down first, then spreads over what holds it up
// to 7 cells, its level (the cell's facing byte; 8 falling) one higher each cell; water nothing feeds drains away.
// Every few world steps: cells near the player all, far loaded ones a set number by turns, frozen ones wait.
const WATER_EVERY = 6, WATER_NEAR = 48, WATER_FAR_TURNS = 64, WATER_NEAR_MOST = 3000;
const waterSim = { due: new Map(), cursor: 0, hold: false };
const SIDE4 = [[1, 0], [-1, 0], [0, 1], [0, -1]];
const waterId = () => blocks.byName.water.id;
const levelAt = (x, y, z) => { const b = world.get(x, y, z); return b === waterId() ? world.facing.get(cellKey(x, y, z)) || 0 : blocks.list[b] && blocks.list[b].wet ? 0 : null; };
// Water could go into: air with no bits.
const waterOpen = (x, y, z) => world.get(x, y, z) === AIR && !world.bits.has(cellKey(x, y, z));
// A cell and those beside it looked at again on the next water step, if any of them is water.
function waterTouch(x, y, z) {
  const near = [[0, 0, 0], [1, 0, 0], [-1, 0, 0], [0, 1, 0], [0, -1, 0], [0, 0, 1], [0, 0, -1]].map(([a, b, c]) => [x + a, y + b, z + c]);
  if (!near.some(c => levelAt(...c) != null)) return;
  for (const c of near) waterSim.due.set(cellKey(...c), c);
}
// Water rests on: a block, or a source. Over open ground or flowing water it only falls.
const waterRests = (x, y, z) => { const L = levelAt(x, y - 1, z); return L == null ? !waterOpen(x, y - 1, z) : L === 0; };
// The level a cell should have: falling under water, else one past the lowest neighbour that rests, none past 7.
function waterWant(x, y, z) {
  if (levelAt(x, y + 1, z) != null) return 8;
  let best = 9;
  for (const [dx, dz] of SIDE4) {
    const L = levelAt(x + dx, y, z + dz); if (L == null || !waterRests(x + dx, y, z + dz)) continue;
    best = Math.min(best, (L === 8 ? 0 : L) + 1);
  }
  return best <= 7 ? best : null;
}
// One cell brought to what it should be: true if it changed.
function waterUpdate(x, y, z) {
  const k = cellKey(x, y, z), L = levelAt(x, y, z);
  if (L === 0 || (L == null && !waterOpen(x, y, z))) return false;
  const want = waterWant(x, y, z); if (want === L) return false;
  if (want == null) world.set(x, y, z, AIR, 'water');
  else { if (L == null) world.set(x, y, z, waterId(), 'water'); world.facing.set(k, want); }
  world.changedChunks.add(world.key(Math.floor(x / CHUNK), Math.floor(y / CHUNK), Math.floor(z / CHUNK)));
  return true;
}
// One water step: the cells due, near ones all, far loaded ones by turns; each changed one wakes those beside it.
function waterTick() {
  const px = player.pos.x, pz = player.pos.z, pcx = Math.floor(px / CHUNK), pcz = Math.floor(pz / CHUNK), now = [], far = [];
  for (const [k, c] of waterSim.due) {
    if (Math.hypot(c[0] - px, c[2] - pz) <= WATER_NEAR) { if (now.length < WATER_NEAR_MOST) now.push([k, c]); }
    else if (Math.max(Math.abs(Math.floor(c[0] / CHUNK) - pcx), Math.abs(Math.floor(c[2] / CHUNK) - pcz)) <= VIEW) far.push([k, c]);
  }
  if (far.length) { const start = waterSim.cursor % far.length; for (let i = 0; i < Math.min(WATER_FAR_TURNS, far.length); i++) now.push(far[(start + i) % far.length]); waterSim.cursor = start + WATER_FAR_TURNS; }
  for (const [k] of now) waterSim.due.delete(k);
  const changed = [];
  for (const [, c] of now) if (waterUpdate(...c)) changed.push(c);
  for (const c of changed) { waterTouch(...c); for (const [dx, dz] of SIDE4) waterSim.due.set(cellKey(c[0] + dx, c[1], c[2] + dz), [c[0] + dx, c[1], c[2] + dz]); waterSim.due.set(cellKey(c[0], c[1] - 1, c[2]), [c[0], c[1] - 1, c[2]]); }
  if (changed.length) { remeshCells(changed); for (const c of changed) fall.queue.push({ kind: 'place', x: c[0], y: c[1] + 1, z: c[2] }); }
  return changed.length;
}
// On the world's step: water every few steps, falling bodies every step; held still for pictures and checks.
function worldMoves() {
  if (!waterSim.hold && sim.steps % WATER_EVERY === 0) waterTick();
  if (!fall.hold) fallStep(SIM_DT);
}
// ---- Survival (Medium 23), with Creative off ----
// The player's health (her body's most, as the creatures have theirs), breath and food. Harm from a fall past 3 blocks
// (1 a block past), from breath run out under water (1 a second) and from lava; healing while fed; at 0 back at the
// world's spawn with the bag kept. All on the world's step but the fall, read as the player lands.
const LIFE = { food: 20, breath: 10, fallSafe: 3, drain: 1 / 90, run: 1 / 30, swim: 1 / 40, breakCost: 0.1, fedAt: 16, healEvery: 4, healCost: 0.5, starveEvery: 5, lavaEvery: 0.5, lavaHarm: 2, keep: 8, forget: 600, kinds: 4 };
const lifeMost = () => KIND_HEALTH.body;
const life = { hp: null, food: LIFE.food, breath: LIFE.breath, t: 0, heal: 0, starve: 0, sting: LIFE.lavaEvery, choke: 0, top: null, ate: [], hold: false, force: false };
// What each food gives, in food points of 20.
const FOODS = { fish: 2, fish_cooked: 5, apple: 4, bread: 5, berries: 2, carrot: 3 };
for (const type of Object.keys(FISH_TYPES)) FOODS[fishItem(type)] = 2;
const creativeOn = () => localStorage.getItem('placer.creative') === '1';
const lifeOn = () => life.force || (!life.hold && !creativeOn() && !bpWorld.on && !flight.on && !params.has('still') && !document.body.classList.contains('filming'));
const lifeHp = () => (life.hp == null ? (life.hp = lifeMost()) : life.hp);
const liquidAt = (x, y, z) => { const b = world.get(Math.floor(x), Math.floor(y), Math.floor(z)); return b === AIR ? null : blocks.list[b].liquid ? blocks.list[b].name : blocks.list[b].wet ? 'water' : null; };
// A red edge on the screen as harm lands; no blood.
const hurtEdge = document.createElement('div'); hurtEdge.id = 'hurt'; document.body.appendChild(hurtEdge);
function lifeHarm(n, why) {
  if (!lifeOn() || n <= 0) return;
  life.hp = Math.max(0, lifeHp() - n);
  hurtEdge.classList.remove('on'); void hurtEdge.offsetWidth; hurtEdge.classList.add('on');
  tell({ did: 'hurt', amount: n, why, hp: life.hp, by: 'you' });
  if (life.hp <= 0) lifeRespawn();
}
// Back at the world's spawn, whole and fed; the bag as it was.
function lifeRespawn() {
  Object.assign(player.pos, world.spawn(8, 8)); player.vel.set(0, 0, 0); player.safe = null;
  Object.assign(life, { hp: lifeMost(), food: LIFE.food, breath: LIFE.breath, heal: 0, starve: 0, choke: 0, top: null });
  keepChunks(true); tell({ did: 'respawned', by: 'you' });
}
// A fall, read each move: the highest point since leaving the ground, and the harm on landing; water breaks a fall.
function lifeFall(y0) {
  const p = player.pos;
  if (!lifeOn() || liquidAt(p.x, p.y + 0.1, p.z) || liquidAt(p.x, p.y + 0.9, p.z)) { life.top = null; return; }
  if (!player.ground) { life.top = Math.max(life.top == null ? y0 : life.top, y0, p.y); return; }
  if (life.top != null) { const d = life.top - p.y; life.top = null; if (d > LIFE.fallSafe) lifeHarm(Math.floor(d - LIFE.fallSafe), 'fall'); }
}
// Work that makes her hungry: breaking a block.
function lifeWork(cost) { if (lifeOn()) life.food = Math.max(0, life.food - cost); }
// One world step of breath, lava, hunger, healing and starving.
function lifeStep(dt) {
  if (!lifeOn()) return;
  life.t += dt; lifeHp();
  const p = player.pos, head = liquidAt(p.x, p.y + (player.eye || 1.6), p.z), body = liquidAt(p.x, p.y + 0.1, p.z) || liquidAt(p.x, p.y + 0.9, p.z);
  if (head) { life.breath = Math.max(0, life.breath - dt); if (!life.breath && (life.choke += dt) >= 1) { life.choke -= 1; lifeHarm(1, 'breath'); } }
  else { life.breath = Math.min(LIFE.breath, life.breath + dt * 5); life.choke = 0; }
  if (body === 'lava') { if ((life.sting += dt) >= LIFE.lavaEvery) { life.sting -= LIFE.lavaEvery; lifeHarm(LIFE.lavaHarm, 'lava'); } } else life.sting = LIFE.lavaEvery;
  const running = keys.has(binds.run) && !player.crouch && Math.hypot(player.vel.x, player.vel.z) > 1;
  life.food = Math.max(0, life.food - dt * (LIFE.drain + (running ? LIFE.run : 0) + (body ? LIFE.swim : 0)));
  if (life.food >= LIFE.fedAt && life.hp < lifeMost()) { if ((life.heal += dt) >= LIFE.healEvery) { life.heal -= LIFE.healEvery; life.hp++; life.food -= LIFE.healCost; } } else life.heal = 0;
  // Starving harms, but never past 1.
  if (life.food <= 0 && life.hp > 1) { if ((life.starve += dt) >= LIFE.starveEvery) { life.starve -= LIFE.starveEvery; lifeHarm(1, 'hunger'); } } else life.starve = 0;
}
// A varied diet: the same food eaten again within the last 8, and not long ago, gives less each time (down to a quarter);
// a fourth different food among them gives one more.
function foodWorth(name) {
  life.ate = life.ate.filter(a => life.t - a.t < LIFE.forget).slice(-LIFE.keep);
  const same = life.ate.filter(a => a.name === name).length, kinds = new Set([...life.ate.map(a => a.name), name]).size;
  return FOODS[name] * Math.max(0.25, 1 - 0.3 * same) + (kinds >= LIFE.kinds ? 1 : 0);
}
function eat(name) {
  if (FOODS[name] == null || life.food >= LIFE.food) return 0;
  const got = foodWorth(name); life.food = Math.min(LIFE.food, life.food + got); life.ate.push({ name, t: life.t });
  tell({ did: 'ate', item: name, got: +got.toFixed(2), by: 'you' });
  return got;
}
// Health, breath, food and the diet's memory as the world keeps them; a world without them starts whole and fed.
const lifeSaved = () => ({ hp: lifeHp(), food: life.food, breath: life.breath, t: life.t, ate: life.ate.map(a => ({ name: a.name, t: a.t })) });
function lifeLoad(v) {
  const num = (x, lo, hi, d) => (typeof x === 'number' && isFinite(x) ? Math.min(hi, Math.max(lo, x)) : d);
  v = v && typeof v === 'object' ? v : {};
  Object.assign(life, { hp: num(v.hp, 1, lifeMost(), lifeMost()), food: num(v.food, 0, LIFE.food, LIFE.food), breath: num(v.breath, 0, LIFE.breath, LIFE.breath), t: num(v.t, 0, 1e12, 0), heal: 0, starve: 0, choke: 0, top: null });
  life.ate = (Array.isArray(v.ate) ? v.ate : []).filter(a => a && FOODS[a.name] != null && typeof a.t === 'number').slice(-LIFE.keep).map(a => ({ name: a.name, t: a.t }));
}
// The food in the hand eaten, the next of it from the bag taken into the hand.
function eatHeld() {
  const it = itemOf(state.handItem); if (!it || !it.food || !eat(it.name)) return false;
  const i = bag.findIndex(c => c.item === it.name); if (i >= 0) bag.splice(i, 1); else handHold(null);
  return true;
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
      c.from = [x, c.walker.y || 0, z, c.walker.quat];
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
  worldMoves(); lifeStep(SIM_DT);
  seen.ms = performance.now() - from;
  sim.seen = seen; sim.cost.steps++; sim.cost.ms += seen.ms; sim.cost.worst = Math.max(sim.cost.worst, seen.ms);
}
// A frame: the steps owed since the last, a few at most, then each near body slid between its last two steps, and the
// pieces' clips and graphs moved on by the frame's time.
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
    if (c.held || c.last !== sim.time) { root.position.set(c.walker.x, c.walker.y || 0, c.walker.z); root.quaternion.copy(c.walker.quat); c.from = null; continue; }
    const f = c.from;
    root.position.set(f[0] + (c.walker.x - f[0]) * a, f[1] + ((c.walker.y || 0) - f[1]) * a, f[2] + (c.walker.z - f[2]) * a);
    root.quaternion.slerpQuaternions(f[3], c.walker.quat, a);
  }
  pieceTick(dt);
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
  scene, camera, canvas, toast, readFile, writeFile: (kind, name, data) => { writeFile(kind, name, data); clipLib.delete(name); stateLib.delete(name); pointLib.delete(name); }, seedClips: clipSeed, seedPoses: kind => stateSeeds.get(kind) || [],
  enter(then) { if (bpWorld.on) then(); else enterBlueprint('Animation', then); },
  kinds: () => [...pieceKinds.keys()],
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
  // In a blueprint with joints the maker opens on that piece, saved first so its kind is known.
  b.onclick = () => { if (pieceEdit.on) pieceEditOn(false); const bp = bpWorld.on && (bpWorld.joints || []).some(j => j.at) ? saveBlueprint() : null; maker.open(bp ? pieceKind(bp.name) : undefined); };
  document.getElementById('bpbar').insertBefore(b, document.getElementById('bpLeave'));
  document.getElementById('bpLeave').addEventListener('click', () => maker.close());
  window.placerMaker = maker;
  document.addEventListener('pointerlockchange', () => { if (maker.on && lockedEl()) lockLet(); });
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
  for (const rec of pieceList.values()) pieceBrain(rec);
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
// A body's joints a Play animation leaves alone: those in none of the parts listed (a limb group, Other, or a joint by
// name); none listed, none left alone.
function partsOffOf(joints, parts) {
  if (!parts.length) return [];
  const inPart = (n, l) => (l === OTHER_PART ? !limbsOf.some(k => limbPattern[k].test(n)) : limbPattern[l] ? limbPattern[l].test(n) : l === n);
  return joints.filter(n => !parts.some(l => inPart(n, l)));
}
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
  clampJoint(id, joint, clamp, all) { return placer.clampJoint(id, joint, clamp, all); },
  lockJoint: (id, joint, health) => placer.lockJoint(id, joint, health),
  hitJoint: (id, joint, from, force) => placer.hitJoint(id, joint, from, force),
  repairLock: (id, joint, amount) => placer.repairLock(id, joint, amount),
  ragdoll: (id, secs) => placer.ragdoll(id, secs),
  override(id, joint, all, kind, w) { const c = creatureList.get(id); if (!c) return; placer.override(id, kind === 'look' ? ['neck'] : all ? below(c.walker.body, joint) : [joint], kind, w); },
  partsOff(id, parts) { const c = creatureList.get(id); return c ? partsOffOf([...c.walker.body.joints.keys()], parts) : []; },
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
// The chat: the last six lines at the bottom left, each for ten seconds. The console: Blueprinting's last fifty.
const chat = { lines: [] }, consoleLines = []; let consoleTotal = 0;
function chatLine(text) { chat.lines.push({ text, at: performance.now() }); if (chat.lines.length > 6) chat.lines.shift(); tell({ did: 'chat', text }); chatDraw(); }
function chatDraw() {
  let el = document.getElementById('chat'); if (!el) { el = document.createElement('div'); el.id = 'chat'; document.body.appendChild(el); }
  const h = chat.lines.map(l => '<div>' + escHtml(l.text) + '</div>').join(''); if (el.dataset.h !== h) { el.dataset.h = h; el.innerHTML = h; }
}
function consoleLine(text) { consoleTotal++; consoleLines.push(text); if (consoleLines.length > 50) consoleLines.shift(); }
const blueprinting = makeBlueprinting({
  makeWindow, creatureKinds: ['body', 'spider', 'chicken', 'fox', 'ferret'], inventoryKey: () => binds.inventory,
  // A pick's list from the world: clips, joints, a piece's states, presses and joints, pieces near, blocks, slots.
  choices(from, n, kind) {
    const k = kind || 'body', ref = n.set.piece, list = {
      clips: () => this.clips(k), joints: () => [''].concat(this.joints(k)), piecestates: () => [''].concat((ref && this.refStates(ref)) || this.pieceStates(k)),
      presses: () => [''].concat(this.presses(k)), pieces: () => [''].concat(this.pieceRefs()), piecejoints: () => [''].concat((ref && this.refJoints(ref)) || this.joints(k)),
      blocks: () => this.blocks(), slots: () => [''].concat(this.slots(k)) }[from];
    return list ? list() : [];
  },
  readFile, writeFile, attach: attachGraph, consoleLast: () => consoleLines[consoleLines.length - 1] || '', consoleCount: () => consoleTotal,
  graphNames: () => [...new Set(files.graphs.map(f => f.name).concat([...graphLib.keys()]))],
  creatures: () => [...creatureList].map(([id, c]) => ({ id, kind: c.walker.kind, brain: c.brain })),
  clips: kind => clipsOf(kind).map(c => c.name),
  pieceStates: kind => statesOf(kind).map(p => p.name),
  pieceRefs: () => [...pieceList.values()].filter(r => Math.hypot(...pieceMid(r).map((v, i) => v - [player.pos.x, player.pos.y, player.pos.z][i])) <= 32).map(r => r.ref),
  refJoints: ref => { const r = [...pieceList.values()].find(r => r.ref === ref); return r ? (r.joints || []).map(j => j.name) : null; },
  refStates: ref => { const r = [...pieceList.values()].find(r => r.ref === ref); return r ? statesOf(r.kind).map(p => p.name) : null; },
  presses: kind => ((pieceKinds.get(kind) || {}).zones || []).map((z, i) => (z.kind === 'use' ? zoneName(z, i) : null)).filter(Boolean),
  kinds: () => [...pieceKinds.keys()],
  slots: kind => ((pieceKinds.get(kind) || {}).zones || []).map((z, i) => (z.kind === 'place' ? zoneName(z, i) : null)).filter(Boolean).concat(slotsOf(pieceKinds.get(kind) || {}).map(s => s.name)),
  parts: kind => (pieceKinds.has(kind) ? (pieceKinds.get(kind).joints || []).map(j => j.name) : limbsOf.concat([OTHER_PART])),
  joints(kind) { if (!jointsOfKind.has(kind)) jointsOfKind.set(kind, [...makeFigure(kind).body.joints.keys()]); return jointsOfKind.get(kind); },
  blocks: () => blocks.list.filter(b => b && b.name && b.name !== 'air' && !b.item).map(b => b.name),
  capture, nameOf, project: id => projectOf(id),
  show(on) {
    for (const id of ['cross']) { const e = document.getElementById(id); if (e) e.style.visibility = on ? '' : 'hidden'; }
    if (on) backToGame(); else { if (lockedEl()) lockLet(); document.getElementById('paused').hidden = true; }
  },
});
{
  const b = document.createElement('button'); b.textContent = 'Blueprinting'; b.id = 'bpGraphs';
  b.onclick = () => blueprinting.open(); document.getElementById('bpbar').insertBefore(b, document.getElementById('bpLeave'));
  window.placerGraphs = blueprinting;
  // The guard graph for the self-test's pictures.
  blueprinting.sample = guardGraph;
  document.addEventListener('pointerlockchange', () => { if (blueprinting.on && lockedEl()) lockLet(); });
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

// Jointed pieces (chapter 60, _Check/1853, 1854): set down, plain blocks and one record; a clip lifts the cells past
// its joints out of the world, swings them as a figure's parts and lays them back as blocks in the new pose. Breaking
// one of its blocks takes the whole piece. Its kind is piece_ and its name.
const pieceKinds = new Map();
const pieceKind = name => 'piece_' + safeName(name);
const clone = o => JSON.parse(JSON.stringify(o));
let pieceIds = 1000000;
function pieceKnown(bp) { if (bp && bp.name && ((bp.joints || []).length || (bp.zones || []).length || (bp.slots || []).length)) { slotsOf(bp); pieceKinds.set(pieceKind(bp.name), bp); } }
// Hidden slots: kept on the piece like pockets and never painted, each a name, a size, what it takes (an item kind
// and or a type, chosen as a broadcast's kind and type), a slot kind and a clip played when something goes in.
const itemKindOf = name => { const it = items.find(i => i.name === name), b = blocks.byName[name]; return (it && it.folder) || (b && b.folder) || ''; };
function slotsOf(o) {
  // An old Hidden Place zone turned into a slot of the list under its zone name, on a blueprint or a saved piece; a
  // saved piece's item in it goes into the slot, and the items and riders of the zones left follow their new places.
  const zs = o.zones || [], keep = [], made = [], at = {}, items = {};
  zs.forEach((z, i) => {
    if (z.kind === 'place' && z.hidden) {
      const s = { name: zoneName(z, i), size: 1 }; if ((z.takes || []).length === 1) s.type = z.takes[0];
      if (!(o.slots || []).some(x => x.name === s.name)) made.push(s);
      if (o.items && o.items[i]) (o.held = o.held || {})[s.name] = [o.items[i]];
    } else { at[i] = keep.length; if (o.items && o.items[i] != null) items[keep.length] = o.items[i]; keep.push(z); }
  });
  if (keep.length < zs.length) {
    o.slots = (o.slots || []).concat(made); o.zones = keep; if (o.items) o.items = items;
    if (Array.isArray(o.standing)) for (const s of o.standing) if (s.zone != null) { s.zone = at[s.zone]; if (s.zone == null) s.rides = false; }
  }
  return o.slots || [];
}
const hiddenSlot = (rec, slot) => (typeof slot === 'string' ? (rec.slots || []).find(s => s.name === slot) || null : null);
const heldIn = (rec, s) => ((rec.held = rec.held || {})[s.name] = rec.held[s.name] || []);
function hiddenPut(rec, s, item, by) {
  const have = heldIn(rec, s);
  if (stacksOf(have.concat(item)).length > (s.size || 1) || !itemLook(item) || (s.kind && itemKindOf(item) !== s.kind) || (s.type && item !== s.type)) return false;
  have.push(item); if (s.plays) piecePlay(rec.id, s.plays);
  if (rec.brain || pieceBrain(rec)) rec.brain.event('item placed', { item, zone: s.name, by });
  return true;
}
function hiddenTake(rec, s) { const it = heldIn(rec, s).shift(); if (it) layLoot(it, rec.name, pieceMid(rec).map(Math.floor)); return it || ''; }
// The record's own blueprint: its cells and bits as places only, with its joints and zones.
const pieceBp = rec => ({ name: rec.name, size: rec.size, cells: rec.cells.map(c => [c[0], c[1], c[2], '', 0]), bits: rec.bits.map(c => [c[0], c[1], c[2], 0, null]), joints: rec.joints, zones: rec.zones });
// A point of the blueprint (its own measure) in the world, turned as it was set down about the middle of its floor.
function pieceWorld(rec, p) {
  const [w, , d] = rec.size, W = rec.q % 2 ? d : w, D = rec.q % 2 ? w : d, r = TURNS[rec.q]([p[0] - w / 2, p[1], p[2] - d / 2]);
  return [rec.origin[0] + r[0] + W / 2, rec.origin[1] + r[1], rec.origin[2] + r[2] + D / 2];
}
const pieceCell = (rec, c) => pieceWorld(rec, [c[0] + 0.5, c[1] + 0.5, c[2] + 0.5]).map(Math.floor);
// The way a block lay in its blueprint, from the way it lies in the world, its part turned w and the piece turned q.
const restWay = (q, w, g) => { for (let f = 0; f < WAYS; f++) if (TURNED[q][compose(w, f)] === g) return f; return 0; };
function pieceIndex(rec) {
  for (const k of rec.keys || []) if (pieceAt.get(k) === rec.id) pieceAt.delete(k);
  rec.keys = posedCells(pieceBp(rec), rec.pose).filter(c => !rec.standing || c.part === 'body').map(c => pieceCell(rec, c.to).join(','));
  for (const k of rec.keys) pieceAt.set(k, rec.id);
}
function pieceForget(rec) {
  for (const k of rec.keys || []) if (pieceAt.get(k) === rec.id) pieceAt.delete(k);
  for (const o of [rec.playing, rec.standing]) if (o) scene.remove(o.holder);
  for (const [cid, c] of creatureList) if (c.seat && c.seat.piece === rec.id) placer.sitOn(cid, null);
  pieceList.delete(rec.id);
  for (const r of pieceList.values()) if (r.links) r.links = r.links.filter(n => n !== rec.refId);
}
// The piece a cell is part of; one whose blocks were taken away another way (an undo) is let go.
function pieceOfCell(x, y, z) {
  const k = x + ',' + y + ',' + z, rec = pieceList.get(pieceAt.get(k)); if (!rec) return null;
  if (!rec.playing && rec.keys.every(c => { const [a, b, e] = c.split(',').map(Number); return world.get(a, b, e) === AIR && !world.bits.has(c); })) { pieceForget(rec); return null; }
  return rec;
}
// A piece's own name in the world, its blueprint's and a number, by which a graph names it (762).
const refFor = name => { const taken = new Set([...pieceList.values()].map(r => r.ref)); let n = 1; while (taken.has(name + ' ' + n)) n++; return name + ' ' + n; };
function pieceLaid(bp, at) {
  slotsOf(bp);
  const id = ++pieceIds, rec = { id, name: bp.name, ref: refFor(bp.name), kind: pieceKind(bp.name), origin: [at.ox, at.oy, at.oz], q: at.q, size: bp.size.slice(), joints: clone(bp.joints || []),
    zones: clone(bp.zones || []), slots: clone(bp.slots || []), held: {}, cells: bp.cells.map(c => c.slice(0, 3)), bits: bp.bits.map(c => c.slice(0, 3)), pose: {}, items: {} };
  pieceList.set(id, rec); pieceKnown(bp); pieceIndex(rec); entNew(rec); pieceBrain(rec);
  return id;
}
// Its graph: its own once saved with the Editor, else the one set to its kind; a brain of its own on a host that knows
// pieces.
function pieceBrain(rec) {
  const g = rec.graph || [...graphLib.values()].find(g => g.kind && g.kind === rec.kind) || null;
  if (!g) { rec.brain = null; return null; }
  if (!rec.brain || rec.brain.graph !== g) rec.brain = makeBrain(g, pieceHost, rec.id);
  return rec.brain;
}
// A slot of a piece by its name or number: one of its place zones, shown or hidden.
const slotIndex = (rec, slot) => (typeof slot === 'number' ? (rec.zones[slot] && rec.zones[slot].kind === 'place' ? slot : -1) : rec.zones.findIndex((z, i) => z.kind === 'place' && zoneName(z, i) === slot));
const pieceMid = rec => pieceWorld(rec, [rec.size[0] / 2, rec.size[1] / 2, rec.size[2] / 2]);
const pieceHost = Object.assign({}, graphHost, {
  pos: who => (pieceList.has(who) ? pieceMid(pieceList.get(who)) : posOf(who)),
  go() {}, halt() {}, face() {}, lookAt() {}, setJoint: (id, joint, mode, opts) => (mode === 'set' ? pieceSetAngle(id, joint, (opts || {}).angles) : []), override() {}, partsOff(id, parts) { const rec = pieceList.get(id); return rec && parts.length ? (rec.joints || []).map(j => j.name).filter(n => !parts.includes(n)) : []; }, stopLayer() {},
  say(id, text) { const rec = pieceList.get(id); if (rec) tell({ did: 'say', by: rec.name, text }); },
  play(id, clip, layer, off) { piecePlay(id, clip, off); },
  slotPut: (id, slot, item) => { const rec = pieceList.get(id), h = rec && hiddenSlot(rec, slot), i = rec && !h ? slotIndex(rec, slot) : -1; return h ? hiddenPut(rec, h, item, rec.name) : i >= 0 && pieceItemPut(id, i, item, rec.name); },
  slotTake: (id, slot) => { const rec = pieceList.get(id), h = rec && hiddenSlot(rec, slot), i = rec && !h ? slotIndex(rec, slot) : -1; return h ? hiddenTake(rec, h) : (i >= 0 && pieceItemTake(id, i, rec.name, 'ground')) || ''; },
  slotKind: (id, slot) => { const rec = pieceList.get(id), h = rec && hiddenSlot(rec, slot), i = rec && !h ? slotIndex(rec, slot) : -1; return h ? h.slotKind || 'plain' : i >= 0 ? rec.zones[i].slotKind || 'plain' : ''; },
  slotOf: (id, slot) => { const rec = pieceList.get(id), h = rec && hiddenSlot(rec, slot), i = rec && !h ? slotIndex(rec, slot) : -1; return h ? heldIn(rec, h)[0] || '' : (i >= 0 && rec.items[i]) || ''; },
  kindOf: id => (pieceList.has(id) ? pieceList.get(id).kind : graphHost.kindOf(id)),
  goState: (id, target, name) => { const rec = target ? [...pieceList.values()].find(r => r.ref === target) : pieceList.get(id); return !!rec && pieceState(rec.id, name); },
  setAmount: (id, target, joint, amount) => { const rec = target ? [...pieceList.values()].find(r => r.ref === target) : pieceList.get(id); return !!rec && pieceAmount(rec.id, joint, amount); },
});
graphHost.setAmount = pieceHost.setAmount;

// Entities (chapter 60): each piece a refID (a plain counter kept with the world), a name given with the Editor, its
// own graph once saved, and the pieces it is connected to, both ways.
const entKind = rec => (ENTITY_KINDS.find(([re]) => re.test(rec.name)) || [null, rec.name])[1];
const entLine = rec => (entKind(rec) === rec.name ? rec.name : entKind(rec) + ' ' + rec.name) + ' ' + rec.refId;
const entByRef = n => [...pieceList.values()].find(r => r.refId === n) || null;
const linksOf = rec => (rec.links || []).map(entByRef).filter(Boolean);
// Its two lines: the name, then smaller its kind, type and refID; with no name the second line alone.
const entHtml = rec => '<span class="en">' + (rec.label ? '<b>' + escHtml(rec.label) + '</b>' : '') + '<i>' + escHtml(entLine(rec)) + '</i></span>';
function entNew(rec) {
  if (!Number.isInteger(rec.refId) || rec.refId < 1 || [...pieceList.values()].some(r => r !== rec && r.refId === rec.refId)) rec.refId = entities.next;
  entities.next = Math.max(entities.next, rec.refId + 1);
  rec.label = String(rec.label || ''); rec.links = Array.isArray(rec.links) ? rec.links.filter(Number.isInteger) : []; if (!rec.graph) delete rec.graph;
}
function linkMake(a, b) { if (!a || !b || a === b) return false; if (!a.links.includes(b.refId)) a.links.push(b.refId); if (!b.links.includes(a.refId)) b.links.push(a.refId); return true; }
function linkDrop(a, b) { if (!a || !b) return false; a.links = a.links.filter(n => n !== b.refId); b.links = b.links.filter(n => n !== a.refId); return true; }
// Send message: to every piece connected (of the kind and type asked, when asked) as its Message received, or a line
// in the chat or the console. How many it reached.
function entSend(id, target, text, kind, type) {
  const rec = pieceList.get(id), from = rec ? rec.label || entLine(rec) : nameOf(id), t = String(text == null ? '' : text).slice(0, 200);
  if (target === 'Chat') { chatLine(from + ': ' + t); return 1; }
  if (target === 'Console') { consoleLine(from + ': ' + t); return 1; }
  if (!rec) return 0;
  const k = String(kind || '').trim().toLowerCase(), ty = String(type || '').trim().toLowerCase(); let n = 0;
  for (const r of linksOf(rec)) {
    if ((k && entKind(r).toLowerCase() !== k) || (ty && r.name.toLowerCase() !== ty)) continue;
    const brain = pieceBrain(r); if (brain) { brain.event('message', { text: t, 'from name': from, kind: entKind(rec), refID: rec.refId }); n++; }
  }
  return n;
}
pieceHost.sendMessage = entSend; graphHost.sendMessage = entSend;
// The Editor at a piece: a right click its menu with Connected; Shift+right click its graph held, or the connect card
// while a connection waits for a piece.
function editorClick(rec, shift) {
  if (!rec) return false;
  if (!shift) return itemMenuOpen(rec);
  if (entities.from != null && entities.from !== rec.id && pieceList.has(entities.from)) return linkCardOpen(rec);
  return editorOpen(rec);
}
// Its graph (its kind's copied the first time) held in Blueprinting on a copy, its name beside it; Save keeps both on
// the piece, closing without it drops the edits.
function editorOpen(rec) {
  if (!rec) return false;
  const kindGraph = [...graphLib.values()].find(g => g.kind && g.kind === rec.kind);
  blueprinting.hold(clone(rec.graph || kindGraph || newGraph(rec.name, rec.kind)), {
    name: rec.label, html: escHtml(entLine(rec)),
    // Saved: the piece runs the copy, its flags kept where the copy still has them.
    save(graph, name) {
      const was = rec.brain && rec.brain.vars;
      rec.graph = clone(graph); rec.label = String(name || '').trim().slice(0, 30); rec.brain = null; pieceBrain(rec);
      if (was && rec.brain) for (const [k, v] of was) if (rec.brain.vars.has(k)) rec.brain.vars.set(k, v);
      itemMenuDraw();
    },
    link() { entities.from = rec.id; },
  });
  return true;
}
// The connect card (_Check/1973): the piece aimed at, then Connect to the piece waiting, and Cancel.
const linkCard = { el: null, id: null };
const linkCardShown = () => !!linkCard.el && !linkCard.el.hidden;
function linkCardOpen(rec) {
  if (!linkCard.el) {
    const el = linkCard.el = document.createElement('div'); el.id = 'linkcard'; el.hidden = true; document.body.appendChild(el);
    el.addEventListener('click', e => { const b = e.target.closest('button'); if (!b) return; if (b.dataset.link) linkMake(pieceList.get(entities.from), pieceList.get(linkCard.id)); entities.from = null; linkCardOpen(null); });
    addEventListener('mousedown', e => { if (linkCardShown() && !el.contains(e.target)) linkCardOpen(null); }, true);
  }
  const was = linkCardShown(), from = rec ? pieceList.get(entities.from) : null;
  linkCard.id = rec && from ? rec.id : null; linkCard.el.hidden = linkCard.id == null;
  if (linkCard.id == null) { if (was) backToGame(); return false; }
  linkCard.el.innerHTML = '<div class="ph">' + entHtml(rec) + '</div><div class="pb"><button data-link="1"><span>Connect to</span>' + entHtml(from) + '</button><button>Cancel</button></div>';
  Object.assign(linkCard.el.style, { left: Math.min(innerWidth / 2 + 14, innerWidth - 260) + 'px', top: Math.min(innerHeight / 2 + 14, innerHeight - 120) + 'px' });
  if (lockedEl()) lockLet();
  return true;
}
// Named pieces within 16 blocks of the eye: their two lines over the block, while no window covers the game; the chat
// aged. The camera is brought up to date first, as a picture camera is set after move() has refreshed it.
const TAG_REACH = 16;
function entTagsTick() {
  let el = document.getElementById('enttags'); if (!el) { el = document.createElement('div'); el.id = 'enttags'; document.body.appendChild(el); }
  let h = ''; const me = [camera.position.x, camera.position.y, camera.position.z]; camera.updateMatrixWorld();
  if (!blueprinting.on && !itemMenuShown()) for (const rec of pieceList.values()) {
    if (!rec.label) continue; const mid = pieceMid(rec); if (Math.hypot(mid[0] - me[0], mid[1] - me[1], mid[2] - me[2]) > TAG_REACH) continue;
    const v = new THREE.Vector3(mid[0], rec.origin[1] + rec.size[1] + 0.3, mid[2]).project(camera);
    if (v.z > 1 || Math.abs(v.x) > 1.1 || Math.abs(v.y) > 1.1) continue;
    h += '<div style="left:' + ((v.x + 1) / 2 * innerWidth).toFixed(1) + 'px;top:' + ((1 - v.y) / 2 * innerHeight).toFixed(1) + 'px">' + entHtml(rec) + '</div>';
  }
  if (el.dataset.h !== h) { el.dataset.h = h; el.innerHTML = h; }
  const old = chat.lines.length; while (chat.lines.length && performance.now() - chat.lines[0].at > 10000) chat.lines.shift(); if (chat.lines.length !== old) chatDraw();
}

// Joint clamps: each kind's default by kind/joint, kept with the world; a creature's or piece's own in its clamps.
const kindClamps = new Map();
const clampOf = (own, kind, joint) => (own && own[joint] !== undefined && own[joint] !== null ? own[joint] : kindClamps.get(kind + '/' + joint) || null);
// Whose joint: a creature (c, with o the same record) or a piece (o), when it has that joint.
function jointOwner(id, joint) {
  const c = creatureList.get(id); if (c) return c.walker.body.joints.has(joint) ? { c, o: c } : null;
  const rec = pieceList.get(id); return rec && pieceBp(rec).joints.some(j => j.name === joint) ? { c: null, o: rec } : null;
}
// A piece's joint swung by a hit: a quarter on its own axis (a hinge's or slide's, else the one its limits open most),
// the way the hit pushes it round its hinge, inside its limits; as fast as its top speed lets. A Collider swing.
function pieceHitSwing(id, joint, from) {
  const rec = pieceList.get(id), bp = pieceBp(rec), j = bp.joints.find(k => k.name === joint); if (rec.playing) return false;
  const cl = placer.jointClamp(id, joint), ax = [0, 1, 2].includes(j.axis) ? j.axis : widestAxis(cl.limits), now = (rec.pose && rec.pose[joint]) || [0, 0, 0];
  const mid = pose => { const cs = posedCells(bp, pose).filter(c => c.part === joint); return cs.length ? [0, 1, 2].map(i => cs.reduce((s, c) => s + c.to[i] + 0.5, 0) / cs.length) : null; };
  const here = mid(rec.pose || {}); if (!here) return false;
  // The way the hit turns it about its axis (from the hinge to the part, crossed with the push), matched to the way
  // each quarter turn goes.
  const w0 = pieceWorld(rec, here), pv = pieceWorld(rec, j.at), e = [0, 0, 0]; e[ax] = 1;
  const a = pieceWorld(rec, j.at.map((v, i) => v + e[i])).map((v, i) => v - pv[i]), r0 = w0.map((v, i) => v - pv[i]), away = w0.map((v, i) => v - from[i]);
  const turnOf = u => (r0[1] * u[2] - r0[2] * u[1]) * a[0] + (r0[2] * u[0] - r0[0] * u[2]) * a[1] + (r0[0] * u[1] - r0[1] * u[0]) * a[2], push = turnOf(away);
  let best = null;
  for (const d of [90, -90]) {
    const to = now.slice(); to[ax] += d; if (to[ax] < cl.limits[ax][0] || to[ax] > cl.limits[ax][1]) continue;
    const m = mid(Object.assign({}, rec.pose, { [joint]: to })), w = pieceWorld(rec, m), score = turnOf(w.map((v, i) => v - pv[i])) * push;
    if (score > 1e-6 && (!best || score > best.score)) best = { to, score };
  }
  if (!best) return false;
  const reach = Math.max(0.5, Math.hypot(...here.map((v, i) => v - j.at[i]))), top = cl.speed ? Math.max(...cl.speed) : 0;
  const frames = Math.max(2, Math.round((top > 0 ? (Math.PI / 2) * reach / top : 0.3) * 12));
  return piecePlay(id, { name: 'hit ' + joint, kind: 'once', frames, fps: 12, collider: true, keys: { [joint]: [{ f: 0, v: now.slice(), ease: 'ease out' }, { f: frames, v: best.to, ease: 'ease out' }] } });
}
// A piece's joint turned to angles (inside its clamp or limits, then on the nearest quarter as its cells lie), played
// as a short clip from where it is.
function pieceSetAngle(id, joint, angles) {
  const rec = pieceList.get(id), j = rec && pieceBp(rec).joints.find(k => k.name === joint); if (!j || !Array.isArray(angles)) return [];
  const lim = placer.jointClamp(id, joint).limits, from = (rec.pose && rec.pose[joint]) || [0, 0, 0];
  const to = [0, 1, 2].map(i => {
    const lo = Math.ceil(lim[i][0] / 90) * 90, hi = Math.floor(lim[i][1] / 90) * 90;
    return lo > hi ? from[i] : Math.max(lo, Math.min(hi, Math.round((+angles[i] || 0) / 90) * 90));
  });
  return piecePlay(id, { name: 'set ' + joint, kind: 'once', frames: 6, fps: 12, keys: { [joint]: [{ f: 0, v: from.slice(), ease: 'ease in-out' }, { f: 6, v: to, ease: 'ease in-out' }] } }) ? [joint] : [];
}
// A named state (771 A): the piece goes to its saved pose at once, as a frame label is gone to. Only a Collider clip
// stops or pushes, so a state never does.
function pieceState(id, name) {
  const rec = pieceList.get(id), s = rec && statesOf(rec.kind).find(p => p.name === name); if (!s) return false;
  const keys = {};
  for (const j of rec.joints || []) { const v = s.v[j.name]; if (Array.isArray(v)) keys[j.name] = [{ f: 0, v: ((rec.pose || {})[j.name] || [0, 0, 0]).slice(), ease: 'ease in-out' }, { f: 1, v: v.slice(0, 3), ease: 'ease in-out' }]; }
  if (!piecePlay(id, { name: 'state ' + name, kind: 'once', frames: 1, fps: 12, keys, exact: true })) return false;
  rec.state = name; tell({ did: 'piece state', piece: rec.name, state: name }); return true;
}
// An amount (771 A): a joint turned that share of the way, 0 to 100, from its Min to its Max as set with the Editor.
function pieceAmount(id, joint, amount) {
  const rec = pieceList.get(id), j = rec && (rec.joints || []).find(k => k.name === joint); if (!j || !Number.isFinite(+amount)) return false;
  const ax = turnAxis(j), lim = (j.limits || [])[ax] || [0, 90], share = Math.max(0, Math.min(100, +amount)) / 100;
  const from = ((rec.pose || {})[joint] || [0, 0, 0]).slice(), to = from.slice(); to[ax] = lim[0] + (lim[1] - lim[0]) * share;
  return piecePlay(id, { name: 'amount ' + joint, kind: 'once', frames: 8, fps: 12, keys: { [joint]: [{ f: 0, v: from, ease: 'ease in-out' }, { f: 8, v: to, ease: 'ease in-out' }] }, exact: true });
}
// A clip on a piece: refused while one plays. Its moving cells pass through blocks and leave them be, unless the clip
// is marked Collider: then it plays until a cell would sweep into a block not its own, stops there and settles on the
// last quarter it stood free on, telling the world it hit; on its way it pushes the player and creatures aside.
function piecePlay(id, name, off) {
  const rec = pieceList.get(id); if (!rec || rec.playing) return false;
  const clip = name && typeof name === 'object' ? name : clipsOf(rec.kind).find(c => c.name === name); if (!clip) return false;
  const bp = pieceBp(rec), secs = clip.frames / (clip.fps || 12), end = Object.assign({}, rec.pose, samplePose(clip, secs)); delete end.anchor;
  for (const j of off || []) { if (rec.pose && rec.pose[j]) end[j] = rec.pose[j]; else delete end[j]; }
  let pose = clip.exact ? end : snapPose(end), next = posedCells(bp, pose).filter(c => c.part !== 'body'), stop = null;
  const now = posedCells(bp, rec.pose).filter(c => c.part !== 'body');
  // Items set on a zone of a moving part ride it: lifted with its cells, laid back where the zone looks after.
  const wayIn = (list, part) => (list.find(c => c.part === part) || {}).way || 0;
  const endOf = zone => ({ to: zoneCell(zoneSpot(bp, rec.zones[zone], pose)), way: wayIn(next, zoneSpot(bp, rec.zones[zone], {}).part) });
  const riders = rec.standing ? [] : Object.keys(rec.items).map(Number).filter(i => rec.zones[i] && rec.zones[i].kind === 'place' && !rec.zones[i].inside).map(i => {
    const rest = zoneSpot(bp, rec.zones[i], {});
    return { zone: i, part: rest.part, from: zoneCell(rest), to: zoneCell(zoneSpot(bp, rec.zones[i], rec.pose)) };
  }).filter(r => r.part !== 'body' && world.bits.has(pieceCell(rec, r.to).join(',')));
  if (clip.collider) {
    const mine = new Set(rec.standing ? [] : now.concat(riders).map(c => pieceCell(rec, c.to).join(',')).concat(rec.keys || []));
    const hits = list => list.find(t => {
      const [x, y, z] = pieceCell(rec, t), k = x + ',' + y + ',' + z, b = world.get(x, y, z);
      return !mine.has(k) && (world.floor(y) || world.bits.has(k) || (b !== AIR && !blocks.list[b].liquid && !blocks.list[b].plant));
    });
    const at = t => { const p = Object.assign({}, rec.pose, samplePose(clip, t)); delete p.anchor; return p; }, n = Math.max(8, clip.frames * 2);
    const moved = (p, exact) => posedCells(bp, p, exact).filter(c => c.part !== 'body').map(c => c.to);
    for (let i = 1; i <= n && !stop; i++) { const t = hits(moved(at(secs * i / n), true)); if (t) stop = { secs: secs * (i - 1) / n, at: pieceCell(rec, t) }; }
    if (stop) {
      pose = Object.assign({}, rec.pose);
      for (let i = Math.floor(stop.secs / secs * n); i > 0; i--) { const p = snapPose(at(secs * i / n)); if (!hits(moved(p, false))) { pose = p; break; } }
      next = posedCells(bp, pose).filter(c => c.part !== 'body');
    }
    if (!stop && hits((rec.standing ? rec.standing.lifted.filter(l => l.rides) : riders).map(r => endOf(r.zone).to))) return false;
  }
  let lifted;
  if (rec.standing) { lifted = rec.standing.lifted; scene.remove(rec.standing.holder); rec.standing = null; }
  else {
    // Each moving cell read from the world as it lies now and turned back to how it lay in its blueprint, then lifted.
    lifted = now.map(c => {
      const [x, y, z] = pieceCell(rec, c.to), k = x + ',' + y + ',' + z, g = world.bits.get(k), f = world.facing.get(k) || 0, rest = restWay(rec.q, c.way, f);
      return { c, at: [x, y, z], b: world.get(x, y, z), rest, grid: g ? turnGrid(unturnGrid(g, f), rest) : null };
    }).concat(riders.map(r => {
      const [x, y, z] = pieceCell(rec, r.to), k = x + ',' + y + ',' + z, g = world.bits.get(k), f = world.facing.get(k) || 0, rest = restWay(rec.q, wayIn(now, r.part), f);
      return { c: { from: r.from, to: r.to, part: r.part }, at: [x, y, z], b: AIR, rest, grid: turnGrid(unturnGrid(g, f), rest), rides: true, zone: r.zone };
    }));
    for (const l of lifted) { world.fill(...l.at, null, 'piece'); meshBits(l.at.join(',')); remesh(...l.at); }
  }
  for (const l of lifted) if (l.rides) l.next = endOf(l.zone);
  const { holder, body } = pieceRig(rec, lifted, rec.pose), anim = makeAnimator(body); anim.play(clip, 0); anim.apply();
  rec.playing = { holder, body, anim, t: 0, secs: stop ? stop.secs : secs, pose, next, lifted, clip: clip.name, sweep: clip.collider ? clip : null, stop };
  tell({ did: 'piece play', piece: rec.name, clip: clip.name });
  return true;
}
// The moving cells as a figure's body of their own, in a holder where the piece stands, posed.
function pieceRig(rec, lifted, pose) {
  const real = { size: rec.size, joints: rec.joints, zones: rec.zones, cells: [], bits: [] }, extra = {};
  for (const l of lifted) {
    if (l.rides) (extra[l.c.part] = extra[l.c.part] || []).push([...l.c.from, l.rest, Array.from(l.grid)]);
    else if (l.grid) real.bits.push([...l.c.from, l.rest, Array.from(l.grid)]); else if (l.b !== AIR) real.cells.push([...l.c.from, blocks.list[l.b].name, l.rest]);
  }
  const body = makeBody(pieceSpec(real, (cells, bits, part) => (part === 'body' ? [] : blueprintMeshes({ size: rec.size, cells, bits: bits.concat(extra[part] || []) })))), holder = new THREE.Group();
  holder.position.set(...pieceWorld(rec, [rec.size[0] / 2, 0, rec.size[2] / 2])); holder.rotation.y = rec.q * Math.PI / 2;
  body.root.position.set(-rec.size[0] / 2, 0, -rec.size[2] / 2); holder.add(body.root); scene.add(holder);
  for (const [n, v] of Object.entries(pose)) body.turn(n, ...v);
  return { holder, body };
}
// Played out: the moving cells laid back as blocks where the clip left them, turned with their part, when every one
// lands in an empty cell; else they stand apart as their own object in the new pose, the blocks there left be.
function pieceSettle(rec) {
  const p = rec.playing;
  if (p.stop) {
    const spot = p.stop.at.map(v => v + 0.5); rec.lastHit = { clip: p.clip, at: p.stop.at };
    tell({ did: 'piece hit', piece: rec.name, clip: p.clip, x: p.stop.at[0], y: p.stop.at[1], z: p.stop.at[2] }); noiseAt(spot, 1, rec.id);
    if (rec.brain || pieceBrain(rec)) rec.brain.event('blocked', { clip: p.clip, spot });
  }
  const spots = p.lifted.map(l => { const to = l.next || p.next.find(c => c.from.join() === l.c.from.join()); return to ? { l, at: pieceCell(rec, to.to), g: TURNED[rec.q][compose(to.way, l.rest)] } : null; }).filter(Boolean);
  // Left between quarter turns, or two cells landing in one, the moving part stands apart as its own object (759).
  const between = Object.values(p.pose).some(v => v.some(d => Math.abs(d - Math.round(d / 90) * 90) > 0.01)), one = new Set(spots.map(s => s.at.join())).size === spots.length;
  if (!between && one && spots.every(s => world.get(...s.at) === AIR && !world.bits.has(s.at.join()))) {
    scene.remove(p.holder); p.holder.traverse(o => { if (o.geometry) o.geometry.dispose(); });
    for (const { l, at: [x, y, z], g } of spots) {
      if (l.grid) world.fill(x, y, z, turnGrid(unturnGrid(l.grid, l.rest), g), 'piece');
      else if (l.b !== AIR) world.set(x, y, z, l.b, 'piece');
      if (g) world.turn(x, y, z, g, 'piece');
      meshBits(x + ',' + y + ',' + z); remesh(x, y, z);
    }
  } else {
    for (const [n, v] of Object.entries(p.pose)) p.body.turn(n, ...v);
    rec.standing = { holder: p.holder, body: p.body, lifted: p.lifted };
  }
  rec.pose = p.pose; rec.playing = null; pieceIndex(rec); drawMap(); itemMenuDraw(rec);
}
// A piece standing apart that the player looks at, nearer than the block looked at.
const standRay = new THREE.Raycaster();
function standingAt() {
  let best = null; standRay.setFromCamera(new THREE.Vector2(0, 0), camera); standRay.far = 7;
  for (const rec of pieceList.values()) if (rec.standing) { const h = standRay.intersectObject(rec.standing.holder, true)[0]; if (h && (!best || h.distance < best.d)) best = { rec, d: h.distance }; }
  return best;
}
function pieceTick(dt) {
  for (const rec of pieceList.values()) {
    if (rec.brain) rec.brain.tick(dt);
    if (rec.presses) pressTick(rec, dt);
    const p = rec.playing; if (!p) continue;
    p.t += dt; p.anim.step(dt); p.anim.apply();
    if (p.sweep) piecePush(rec, p);
    if (p.t >= p.secs) pieceSettle(rec);
  }
}
// A Collider clip on its way: the player and any creature standing in a cell its moving part sweeps through now are
// pushed out, away from the piece, to the nearest spot clear of it and of blocks.
function piecePush(rec, p) {
  const pose = Object.assign({}, rec.pose, samplePose(p.sweep, Math.min(p.t, p.secs))); delete pose.anchor;
  const swept = new Set(posedCells(pieceBp(rec), pose, true).filter(c => c.part !== 'body').map(c => pieceCell(rec, c.to).join(','))), mid = pieceMid(rec);
  const inside = (x, y, z) => [0, 1].some(h => swept.has(Math.floor(x) + ',' + (Math.floor(y) + h) + ',' + Math.floor(z)));
  const solid = (x, y, z) => [0, 1].some(h => { const b = world.get(Math.floor(x), Math.floor(y) + h, Math.floor(z)); return b !== AIR && !blocks.list[b].liquid && !blocks.list[b].plant; });
  const out = (x, y, z) => {
    if (!inside(x, y, z)) return null;
    let dx = x - mid[0], dz = z - mid[2]; const l = Math.hypot(dx, dz) || 1; dx /= l; dz /= l;
    for (let s = 0.25; s <= 3; s += 0.25) for (const [a, b] of [[dx, dz], [-dz, dx], [dz, -dx]]) { const nx = x + a * s, nz = z + b * s; if (!inside(nx, y, nz) && !solid(nx, y, nz)) return [nx, nz]; }
    return null;
  };
  const me = out(player.pos.x, player.pos.y, player.pos.z); if (me) { player.pos.x = me[0]; player.pos.z = me[1]; }
  for (const c of creatureList.values()) { const w = c.walker, to = out(w.x, w.y || 0, w.z); if (to) w.place(to[0], w.y || 0, to[1], w.heading); }
}
// Broken: every block of it goes, in one undo step, and the record with them.
function pieceBreak(x, y, z, by) {
  const rec = pieceOfCell(x, y, z); if (!rec) return false;
  if (rec.playing) return true;
  const cells = rec.keys.map(k => k.split(',').map(Number));
  record(cells, () => { for (const c of cells) { world.fill(...c, null, by); meshBits(c.join(',')); remesh(...c); } return true; });
  pieceForget(rec); tell({ did: 'break piece', piece: rec.name, x, y, z, by: by || 'you' });
  return true;
}
// The place zone whose painted face (a cell of the piece and the way it looks, in the world) is this one.
function pieceZoneAt(rec, cell, normal) {
  const bp = pieceBp(rec), posed = new Map(posedCells(bp, rec.pose).map(c => [c.from.join(), c.to]));
  return rec.zones.findIndex(zn => {
    if (zn.kind !== 'place') return false;
    const s = zoneSpot(bp, zn, rec.pose), n = TURNS[rec.q](s.normal).map(Math.round);
    return n.join() === normal.join() && zn.cells.some(c => posed.has(c.join()) && pieceCell(rec, posed.get(c.join())).join() === cell.join());
  });
}
// Used, by the player, her or a creature: an item set on a place zone taken back; a place zone given the item held;
// else its Interact event.
function pieceUse(x, y, z, by, normal, item, fromHand) {
  const at = pieceItemAt(x, y, z); if (at) return pieceItemTake(at.rec.id, at.zone, by);
  const rec = pieceOfCell(x, y, z); if (!rec) return false;
  if (item && normal) { const i = pieceZoneAt(rec, [x, y, z], normal); if (i >= 0) return pieceItemPut(rec.id, i, item, by, fromHand); }
  return pieceInteract(rec, x, y, z, by);
}
function pieceInteract(rec, x, y, z, by) {
  const zi = pieceUseZone(rec, [x, y, z]); if (zi >= 0) return zonePress(rec, zi, by);
  if (by === 'player' && (useChoices(rec).length > 1 || seatRows(rec).length)) useCardOpen(rec);
  if (rec.brain || pieceBrain(rec)) rec.brain.event('interact', { by });
  tell({ did: 'interact', piece: rec.name, x, y, z, by: by === 'player' ? 'you' : typeof by === 'number' ? nameOf(by) : by });
  return true;
}
// A creature's Interact with: the nearest cell of a piece within its reach of the place given.
function pieceUseNear(p, by) {
  const c = p.map(Math.floor); let best = null, bd = Infinity;
  for (let dx = -2; dx <= 2; dx++) for (let dy = -2; dy <= 2; dy++) for (let dz = -2; dz <= 2; dz++) {
    const k = [c[0] + dx, c[1] + dy, c[2] + dz], rec = pieceList.get(pieceAt.get(k.join(','))); if (!rec) continue;
    const d = Math.hypot(k[0] + 0.5 - p[0], k[1] + 0.5 - p[1], k[2] + 0.5 - p[2]);
    if (d <= zoneReach(rec) + 0.5 && d < bd) { bd = d; best = k; }
  }
  return !!best && pieceUse(...best, by);
}
// How far, in blocks, her or a creature stands to use a piece's Sit, Lie or Use zone when the zone sets no reach.
const ZONE_REACH = 1.5;
function zoneReach(rec) { const r = rec.zones.filter(z => z.kind !== 'place').map(z => z.reach || ZONE_REACH); return r.length ? Math.max(...r) : ZONE_REACH; }
// A zone's cells where they are in the world now, as its piece stands.
function pieceZoneCells(rec, i) {
  const zn = rec.zones[i]; if (!zn) return [];
  const posed = new Map(posedCells(pieceBp(rec), rec.pose).map(c => [c.from.join(), c.to]));
  return zn.cells.filter(c => posed.has(c.join())).map(c => pieceCell(rec, posed.get(c.join())));
}
const pieceUseZone = (rec, cell) => rec.zones.findIndex((zn, i) => zn.kind === 'use' && pieceZoneCells(rec, i).some(c => c.join() === cell.join()));
// A Use zone that plays: its first clip, the next use its Then clip, and back again.
function zonePlays(rec, i) {
  const zn = rec.zones[i]; if (!zn || !zn.plays) return false;
  rec.useNext = rec.useNext || {};
  const name = rec.useNext[i] && zn.then ? zn.then : zn.plays;
  if (!(statesOf(rec.kind).some(p => p.name === name) ? pieceState(rec.id, name) : itemMenuClip(rec, name))) return false;
  rec.useNext[i] = name === zn.plays && !!zn.then; return true;
}
// A Press zone pressed (a right click, her or a creature): Pressed on the piece's graph with its name and on or off;
// its clip or state; its look. Sink takes the cap (its depth in layers under the face) in as one part, Light brightens
// it, Toggle holds it until pressed again.
const PRESS_TAP = 0.3, PRESS_RATE = 0.04;
function zonePress(rec, i, by) {
  const zn = rec.zones[i]; if (!zn) return false;
  const p = (rec.presses = rec.presses || {})[i] = (rec.presses || {})[i] || { k: 0, lit: false, on: false, t: 0, step: 0, orig: null };
  if (zn.toggle) p.on = !p.on; else { p.on = true; p.t = PRESS_TAP; }
  pressDraw(rec, i);
  const name = zoneName(zn, i);
  // A graph made before Pressed with no Pressed card hears an Interact as it did.
  if (rec.brain || pieceBrain(rec)) { rec.brain.event('pressed', { zone: name, by, on: zn.toggle ? p.on : true }); if (!rec.brain.graph.pages.some(pg => pg.nodes.some(n => n.type === 'pressed'))) rec.brain.event('interact', { by }); }
  tell({ did: 'press', piece: rec.name, zone: name, on: p.on, by: by === 'player' ? 'you' : typeof by === 'number' ? nameOf(by) : by });
  zonePlays(rec, i);
  return true;
}
// A Press zone's sink depth in bits, from 1 to a whole cell.
const pressDepth = zn => Math.max(1, Math.min(16, Math.round(zn.depth || 1)));
// Its cap drawn where the press has it: taken from the cells as they were, moved in by k bits, lit while on.
function pressDraw(rec, i) {
  const zn = rec.zones[i], p = rec.presses && rec.presses[i]; if (!zn || !p) return;
  const want = p.on && zn.sink ? pressDepth(zn) : 0, lit = p.on && !!zn.light;
  if (p.k === want && p.lit === lit) return;
  p.k = want; p.lit = lit;
  const n = TURNS[rec.q](zoneSpot(pieceBp(rec), zn, rec.pose).normal).map(Math.round), a = n.findIndex(v => v !== 0), s = n[a] || 1, layers = zn.sink ? pressDepth(zn) : 1;
  p.orig = p.orig || {};
  for (const c of pieceZoneCells(rec, i)) {
    const k = c.join(), g = world.bits.get(k); if (!g && !p.orig[k]) continue;
    const from = p.orig[k] = p.orig[k] || Uint32Array.from(g);
    if (!p.k && !p.lit) { world.bits.set(k, Uint32Array.from(from)); meshBits(k); continue; }
    const out = Uint32Array.from(from), at = [0, 0, 0], depthOf = v => (s > 0 ? BITS - 1 - v : v);
    // The cap starts at the first filled layer under the face.
    let top = BITS; for (let y = 0; y < BITS; y++) for (let z = 0; z < BITS; z++) for (let x = 0; x < BITS; x++) if (from[bitAt(x, y, z)]) { at[0] = x; at[1] = y; at[2] = z; top = Math.min(top, depthOf(at[a])); }
    const inCap = () => depthOf(at[a]) >= top && depthOf(at[a]) < top + layers;
    for (let y = 0; y < BITS; y++) for (let z = 0; z < BITS; z++) for (let x = 0; x < BITS; x++) { at[0] = x; at[1] = y; at[2] = z; if (inCap()) out[bitAt(x, y, z)] = 0; }
    for (let y = 0; y < BITS; y++) for (let z = 0; z < BITS; z++) for (let x = 0; x < BITS; x++) {
      at[0] = x; at[1] = y; at[2] = z; const v = from[bitAt(x, y, z)]; if (!v || !inCap()) continue;
      at[a] -= s * p.k; if (at[a] < 0 || at[a] >= BITS) continue;
      const col = lit ? [16, 8, 0].reduce((o, sh) => o | (Math.min(255, Math.round(((v >> sh) & 255) * 1.45 + 40)) << sh), v & 0xff000000) >>> 0 : v;
      out[bitAt(at[0], at[1], at[2])] = col;
    }
    world.bits.set(k, out); meshBits(k);
  }
  if (!p.k && !p.lit) p.orig = null;
}
// Each tick: a tap's time running out springs its button back.
function pressTick(rec, dt) {
  for (const [i, p] of Object.entries(rec.presses || {})) {
    const zn = rec.zones[i]; if (!zn) continue;
    if (!zn.toggle && p.on && (p.t -= dt) <= 0) { p.on = false; pressDraw(rec, +i); }
  }
}
// The floating Use card (789 B): a click on a piece that cannot tell which of its Use zones is meant (a cell in none of
// them, two or more shown that play) asks at the cursor; a name picked plays it, a click off it or Esc closes it.
const useChoices = rec => rec.zones.map((z, i) => i).filter(i => rec.zones[i].kind === 'use' && !rec.zones[i].hidden && rec.zones[i].plays);
const seatZone = zn => (zn.kind === 'sit' || zn.kind === 'lie') && !zn.hidden;
// The body a pick on the card seats: the nearest one not fallen to the piece's first sit or lie zone.
function seatBody(rec) {
  const i = rec.zones.findIndex(seatZone); if (i < 0) return null;
  const at = pieceWorld(rec, zoneSpot(pieceBp(rec), rec.zones[i], rec.pose).at); let best = null, bd = Infinity;
  for (const [cid, c] of creatureList) {
    if (c.walker.kind !== 'body' || c.rag) continue;
    const d = Math.hypot(c.walker.x - at[0], c.walker.y - at[1], c.walker.z - at[2]); if (d < bd) { bd = d; best = cid; }
  }
  return best;
}
// The words of a piece's sit and lie zones, each with the clips of that body answering it, in the zones' order.
function seatRows(rec) {
  const who = seatBody(rec); if (who == null) return [];
  const c = creatureList.get(who), own = clipsOf(c.walker.kind).filter(k => clipFits(k, c.walker.body.joints)), rows = [];
  rec.zones.forEach((zn, i) => {
    if (!seatZone(zn)) return;
    for (const word of zoneWords(zoneName(zn, i))) {
      const clips = own.filter(k => actionWord(k.name) === word).map(k => k.name);
      if (clips.length && !rows.some(r => r.word === word)) rows.push({ word, clips });
    }
  });
  return rows;
}
// A word picked on the card: that body on the nearest free zone of the piece listing it, with the clip named or one
// of the word's at random.
function useSeat(rec, word, clip) {
  const who = seatBody(rec); if (who == null) return false;
  const w = creatureList.get(who).walker; let zone = -1, bd = Infinity;
  rec.zones.forEach((zn, i) => {
    if (!seatZone(zn) || !zoneWords(zoneName(zn, i)).includes(word)) return;
    for (const [cid, o] of creatureList) if (cid !== who && o.seat && o.seat.piece === rec.id && o.seat.zone === i) return;
    const at = pieceWorld(rec, zoneSpot(pieceBp(rec), zn, rec.pose).at), d = Math.hypot(at[0] - w.x, at[1] - w.y, at[2] - w.z);
    if (d < bd) { bd = d; zone = i; }
  });
  return zone >= 0 && placer.sitOn(who, rec.id, zone, clip ? { word, pick: clip } : { word });
}
const useCard = { el: null, id: null, at: null, open: new Set() };
const useCardShown = () => !!useCard.el && !useCard.el.hidden;
// The card's rows: the Press zones by name; a word with two or more clips a folder (random, then each clip) and a
// word with one a plain row.
function useCardDraw(rec) {
  const btn = (attrs, label, inner, cls) => '<button' + (cls ? ' class="' + cls + '"' : '') + attrs + ' data-label="' + escHtml(label) + '">' + inner + '</button>';
  const rows = useChoices(rec).map(i => { const name = zoneName(rec.zones[i], i); return btn(' data-use="' + i + '"', name, escHtml(name)); });
  for (const r of seatRows(rec)) {
    const w = escHtml(r.word);
    if (r.clips.length === 1) { rows.push(btn(' data-word="' + w + '" data-clip="' + escHtml(r.clips[0]) + '"', r.word, w)); continue; }
    const open = useCard.open.has(r.word);
    rows.push(btn(' data-word="' + w + '"', r.word + ' ' + r.clips.length, '<i></i><span>' + w + '</span><b>' + r.clips.length + '</b>', 'word' + (open ? ' open' : '')));
    if (open) for (const clip of [''].concat(r.clips)) rows.push(btn(' data-word="' + w + '" data-clip="' + escHtml(clip) + '"', r.word + '/' + (clip || 'random'), escHtml(clip || 'random'), 'kid'));
  }
  useCard.el.innerHTML = '<div class="ph"><b>Use</b><span>' + escHtml(rec.name || '') + '</span></div><div class="pb">' + rows.join('') + '</div>';
  const [x, y] = useCard.at;
  Object.assign(useCard.el.style, { left: Math.min(x, innerWidth - 180) + 'px', top: Math.max(0, Math.min(y, innerHeight - 40 - 30 * rows.length)) + 'px' });
}
function useCardOpen(rec, at) {
  if (!useCard.el) {
    const el = useCard.el = document.createElement('div'); el.id = 'usecard'; el.hidden = true; document.body.appendChild(el);
    el.addEventListener('click', e => {
      const b = e.target.closest('[data-use],[data-word]'), r = b && pieceList.get(useCard.id); if (!b) return;
      if (b.dataset.word != null && b.dataset.clip == null) { const w = b.dataset.word; if (!useCard.open.delete(w)) useCard.open.add(w); if (r) useCardDraw(r); return; }
      useCardOpen(null); if (!r) return;
      if (b.dataset.use != null) zonePress(r, +b.dataset.use, 'player'); else useSeat(r, b.dataset.word, b.dataset.clip);
    });
    addEventListener('mousedown', e => { if (useCardShown() && !el.contains(e.target)) useCardOpen(null); }, true);
  }
  const was = useCardShown(); useCard.id = rec ? rec.id : null; useCard.el.hidden = !rec; useCard.open.clear();
  if (!rec) { if (was) backToGame(); return false; }
  useCard.at = at || [innerWidth / 2 + 14, innerHeight / 2 + 14];
  useCardDraw(rec);
  if (lockedEl()) lockLet();
  return true;
}
graphHost.interact = (p, id) => pieceUseNear(p, id);
// A seat's clip: its own answering the zone's words (or the word asked), one forced or picked by name; else its Sit
// or Lie.
function seatClip(c, zn, i, ask) {
  const own = clipsOf(c.walker.kind), words = zoneWords(ask.word || zoneName(zn, i)), others = [].concat(...clipLib.values());
  return actionClip(own, words, { force: ask.force, pick: ask.pick, others, joints: c.walker.body.joints, rand: ask.rand }) || own.find(k => k.name === zn.kind) || null;
}
// The nearest free sit or lie zone to a place within reach, of the word when one is asked: its piece and zone.
function seatNear(p, word, reach, self) {
  let best = null, bd = reach;
  for (const [id, rec] of pieceList) rec.zones.forEach((zn, i) => {
    if ((zn.kind !== 'sit' && zn.kind !== 'lie') || (word && !zoneWords(zoneName(zn, i)).includes(actionWord(word)))) return;
    for (const [cid, o] of creatureList) if (cid !== self && o.seat && o.seat.piece === id && o.seat.zone === i) return;
    const at = pieceWorld(rec, zoneSpot(pieceBp(rec), zn, rec.pose).at), d = Math.hypot(at[0] - p[0], at[1] - p[1], at[2] - p[2]);
    if (d < bd) { bd = d; best = [id, i]; }
  });
  return best;
}
graphHost.sitOn = (id, p, word, force, reach, rand) => { const at = p || posOf(id), s = at && seatNear(at, word, reach, id); return (s && placer.sitOn(id, s[0], s[1], { word, force, rand })) || null; };
graphHost.getUp = id => { const c = creatureList.get(id); return !!c && !!c.seat && placer.sitOn(id, null); };
pieceHost.interact = graphHost.interact;
{ const was = graphHost.brainOf; graphHost.brainOf = id => (pieceList.has(id) ? pieceList.get(id).brain : was(id)); pieceHost.brainOf = graphHost.brainOf; }

// An item set on a place zone by whoever holds it: its block of bits in the cell the zone's face looks into, facing
// the zone's arrow; one inside its piece is kept in the record only, any item or block. "item placed" fires on the
// piece's graph. From the player's hand it is used up.
for (const k of Object.keys(KITCHEN)) catches[k] = { label: KITCHEN[k].label, icon: itemIcon(k) };
// Worn things are carried in the bag, one to a cell, and put on in the WEARING window.
for (const [k, w] of Object.entries(WEARABLES)) catches[k] = { label: w.label, icon: wearIcon(k) };
// What a slot or the bag can hold, by name: a catch, a kitchen item or a block, with its label and picture.
function itemLook(name) {
  if (catches[name]) return catches[name];
  const b = blocks.byName[name]; return b && b.faces && !b.hidden ? { label: b.label, icon: b.icon } : null;
}
// How many of one item a bag cell or a hidden slot holds as one stack: worn items 1, throwables 24, tools 16 while
// unused, blocks, parts, food and the rest 64.
function stackSize(name) {
  const it = items.find(i => i.name === name);
  return !it ? (WEARABLES[name] ? 1 : 64) : it.worn ? 1 : it.thrown ? 24 : it.folder === 'Tools' ? 16 : 64;
}
// A list of item names as stacks, in the order first met: each name split into full stacks and what is left.
function stacksOf(names) {
  const counts = new Map(); for (const n of names) counts.set(n, (counts.get(n) || 0) + 1);
  const out = []; for (const [item, n] of counts) { const s = stackSize(item); for (let k = n; k > 0; k -= s) out.push({ item, n: Math.min(s, k) }); }
  return out;
}
const bagStacks = () => stacksOf(bag.filter(c => itemLook(c.item)).map(c => c.item));
const pieceItemCell = (rec, zone) => pieceCell(rec, zoneCell(zoneSpot(pieceBp(rec), rec.zones[zone], rec.pose)));
function pieceItemPut(id, zone, item, by, fromHand) {
  const rec = pieceList.get(id), zn = rec && rec.zones[zone]; if (!zn || zn.kind !== 'place' || rec.playing || rec.items[zone] || !itemLook(item)) return false;
  if ((zn.takes || []).length && !zn.takes.includes(item)) return false;
  if (zn.inside) return pieceItemSet(rec, zone, item, by, fromHand);
  if (!itemGrid(item)) return false;
  const s = zoneSpot(pieceBp(rec), zn, rec.pose); if (rec.standing && s.part !== 'body') return false;
  const grid = itemGrid(item), cell = pieceCell(rec, zoneCell(s)), k = cell.join(',');
  if (world.get(...cell) !== AIR || world.bits.has(k)) return false;
  const ahead = TURNS[rec.q](s.ahead).map(Math.round), f = ahead[1] ? 0 : [0, 1, 2, 3].find(q => TURNS[q]([0, 0, 1]).map(Math.round).join() === ahead.join()) || 0;
  record([cell], () => { world.fill(...cell, turnGrid(grid, f), by); if (f) world.turn(...cell, f, by); meshBits(k); remesh(...cell); return true; });
  return pieceItemSet(rec, zone, item, by, fromHand);
}
function pieceItemSet(rec, zone, item, by, fromHand) {
  rec.items[zone] = item; if (fromHand) handHold(null);
  if (rec.brain || pieceBrain(rec)) rec.brain.event('item placed', { item, zone: zoneName(rec.zones[zone], zone), by: by === 'you' ? 'player' : by });
  tell({ did: 'item placed', piece: rec.name, item, by: by === 'player' ? 'you' : by || 'you' });
  itemMenuDraw(rec);
  return true;
}
// The item set on a zone in a cell, and one taken back: into the player's empty hand, else the bag of whoever took it.
function pieceItemAt(x, y, z) {
  const k = x + ',' + y + ',' + z; if (!world.bits.has(k)) return null;
  for (const rec of pieceList.values()) if (!rec.playing) for (const zone of Object.keys(rec.items).map(Number)) if (rec.zones[zone] && !rec.zones[zone].inside && pieceItemCell(rec, zone).join(',') === k) return { rec, zone };
  return null;
}
// into: 'bag' for the bag, 'ground' lying at the slot to be picked up (a graph taking it out), or a cell to lie in.
function pieceItemTake(id, zone, by, into) {
  const rec = pieceList.get(id), item = rec && rec.items[zone]; if (!item || rec.playing) return false;
  const cell = pieceItemCell(rec, zone), k = cell.join(','), who = by === 'player' ? 'you' : by || 'her';
  if (!rec.zones[zone].inside && world.bits.has(k)) record([cell], () => { world.fill(...cell, null, who); meshBits(k); remesh(...cell); return true; });
  delete rec.items[zone];
  if (Array.isArray(into)) layLoot(item, who, into, 1, LOOT_WAIT);
  else if (into === 'ground') layLoot(item, who, cell);
  else if (by === 'player' && into !== 'bag' && state.slot === HAND && state.handItem == null) handHold(item); else bag.push({ item, by: who, at: Date.now() });
  tell({ did: 'item taken', piece: rec.name, item, by: who });
  itemMenuDraw(rec);
  return item;
}
// The hand (slot 0) holding a kitchen item, a food or the Editor, or empty again.
function handHold(item) {
  const i = item ? items.findIndex(it => (it.kitchen || it.food || it.name === 'editor') && it.name === item) : -1;
  state.handItem = i >= 0 ? ITEM + i : null; if (i >= 0) state.slot = HAND;
  drawBars(); heldShow();
  return state.handItem != null;
}
// What a right click with the hand or a kitchen item does where the player looks; a piece standing apart if nearer.
function handUse() {
  const hit = pointAt(), stand = standingAt(), near = hit ? camera.position.distanceTo(new THREE.Vector3(hit.x + 0.5, hit.y + 0.5, hit.z + 0.5)) : Infinity;
  if (stand && stand.d < near) return pieceInteract(stand.rec, ...pieceMid(stand.rec).map(Math.floor), 'player');
  if (hit && hit.from) return placer.use(hit.x, hit.y, hit.z, [hit.from[0] - hit.x, hit.from[1] - hit.y, hit.from[2] - hit.z]);
  return false;
}
// A right click at a piece, an item set on it or a part standing apart, used as with the hand; nothing elsewhere.
function rightUse() {
  const hit = pointAt(), stand = standingAt(), near = hit ? camera.position.distanceTo(new THREE.Vector3(hit.x + 0.5, hit.y + 0.5, hit.z + 0.5)) : Infinity;
  if (stand && stand.d < near) return handUse();
  return !!hit && (!!pieceItemAt(hit.x, hit.y, hit.z) || !!pieceOfCell(hit.x, hit.y, hit.z)) && handUse();
}
// The piece the player looks at: one standing apart if nearer, else the one whose block or set item is pointed at.
function pieceLookedAt() {
  const hit = pointAt(), stand = standingAt(), near = hit ? camera.position.distanceTo(new THREE.Vector3(hit.x + 0.5, hit.y + 0.5, hit.z + 0.5)) : Infinity;
  if (stand && stand.d < near) return stand.rec;
  if (!hit) return null;
  const at = pieceItemAt(hit.x, hit.y, hit.z); return at ? at.rec : pieceOfCell(hit.x, hit.y, hit.z);
}
// The item menu (779, _Check/1898), in Blueprinting's look: down its side the bag (a backpack's slots under their own
// head when one is on) or every block, searched; beside it the piece's shown places as slots items are dragged into and
// out of, its shown Use zones and the values exposed on its graph and joints. With the Editor in hand the pieces it is
// connected to too.
const BAG_SLOTS = 12;
// The bag tab's storage in two counts: Body (her pockets and what worn clothing holds) and Packs (the backpack and every
// other carry item, each with the kind its slots take first: a potion bag potions, a toolbelt tools; the backpack any).
const clothes = new Map(), carried = new Map(), storeSum = m => [...m.values()].reduce((n, v) => n + v, 0);
const storeParts = () => [{ group: 'Body', name: 'Body', size: BAG_SLOTS + storeSum(clothes), takes: '' }]
  .concat(state.backpack ? [{ group: 'Packs', name: 'Backpack', size: state.backpack, takes: '' }] : [], [...carried].map(([name, c]) => ({ group: 'Packs', name, size: c.size, takes: c.takes })));
const storeGroups = () => storeParts().reduce((out, x) => { const g = out.find(o => o.name === x.group); if (g) g.size += x.size; else out.push({ name: x.group, size: x.size }); return out; }, []);
const itemFolder = name => ((items.find(i => i.name === name) || blocks.byName[name] || {}).folder || '');
// The stacks laid into the parts: each pack with a kind takes its own kind first, then the backpack, Body and the
// other packs take the rest in turn; the last part takes any over.
function storeLaid(stacks) {
  const parts = storeParts().map(x => Object.assign(x, { list: [] })), rest = [];
  for (const s of stacks) { const x = parts.find(x => x.takes && x.takes === itemFolder(s.item) && x.list.length < x.size); if (x) x.list.push(s); else rest.push(s); }
  const order = parts.filter(x => x.name === 'Backpack').concat(parts.filter(x => x.name !== 'Backpack'));
  for (const s of rest) (order.find(x => x.list.length < x.size) || order[order.length - 1]).list.push(s);
  return parts;
}
function editorInHand() { return heldId() === EDITOR; }
function itemMenuShown() { return !!itemMenu.root && !itemMenu.root.hidden; }
const escHtml = t => String(t).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/"/g, '&quot;');
const capFirst = t => t.charAt(0).toUpperCase() + t.slice(1);
function itemMenuBuild() {
  const r = document.createElement('div'); r.id = 'imenu'; r.className = 'win'; r.hidden = true;
  r.innerHTML = '<div class="wt"><span class="tt"></span><span class="x" data-close="imenu">&#10005;</span></div><div class="bw"><div class="inv">'
    + '<div class="tabs"><span data-tab="bag">Bag</span><span data-tab="all">All blocks</span></div>'
    + '<label class="srch"><svg width="12" height="12" viewBox="0 0 12 12"><circle cx="5" cy="5" r="3.6" fill="none" stroke="currentColor" stroke-width="1.4"/><path d="M7.7 7.7L11 11" stroke="currentColor" stroke-width="1.4"/></svg><input spellcheck="false"></label>'
    + '<div class="sl"></div><div class="ft"></div></div><div class="cv"></div></div>';
  document.body.appendChild(r); itemMenu.root = r;
  const tip = document.createElement('div'); tip.id = 'imTip'; tip.hidden = true; document.body.appendChild(tip);
  makeWindow(r, () => itemMenuOpen(null));
  r.querySelector('.x').onclick = () => itemMenuOpen(null);
  r.querySelector('.tabs').onclick = e => { const t = e.target.dataset.tab; if (t) { itemMenu.tab = t; itemMenuDraw(); } };
  r.querySelector('input').oninput = e => { itemMenu.q = e.target.value.trim().toLowerCase(); itemMenuDraw(); };
  r.addEventListener('mouseover', e => { const t = e.target.closest('[data-tip]'); tip.hidden = !t; if (!t) return; const b = t.getBoundingClientRect(); tip.textContent = t.dataset.tip; tip.style.left = (b.right + 4) + 'px'; tip.style.top = (b.bottom + 2) + 'px'; });
  r.addEventListener('mouseleave', () => { tip.hidden = true; });
  // Dragged: from the side onto an empty slot, from a slot back onto the side (into the bag).
  r.addEventListener('dragstart', e => {
    const t = e.target.closest('[data-item], .slot'); if (!t) return;
    itemMenu.drag = t.dataset.item ? { item: t.dataset.item, src: t.dataset.src, n: Number(t.dataset.n) || 1 } : { zone: Number(t.dataset.zone) };
    e.dataTransfer.setData('text/plain', 'placer'); e.dataTransfer.effectAllowed = 'move'; tip.hidden = true;
  });
  r.addEventListener('dragend', () => { itemMenu.drag = null; for (const d of r.querySelectorAll('.drop')) d.classList.remove('drop'); });
  r.addEventListener('dragover', e => {
    const d = itemMenu.drag; if (!d) return;
    const slot = e.target.closest('.slot'), inv = e.target.closest('.inv');
    if ((slot && d.item && !slot.style.backgroundImage) || (inv && d.zone != null)) { e.preventDefault(); if (slot) slot.classList.add('drop'); }
  });
  r.addEventListener('dragleave', e => { const slot = e.target.closest('.slot'); if (slot) slot.classList.remove('drop'); });
  r.addEventListener('drop', e => {
    e.preventDefault(); const d = itemMenu.drag; itemMenu.drag = null; if (!d) return;
    const slot = e.target.closest('.slot');
    if (slot && d.item) itemMenuPut(Number(slot.dataset.zone), d.item, d.src);
    else if (e.target.closest('.inv') && d.zone != null) pieceItemTake(itemMenu.id, d.zone, 'player', 'bag');
    itemMenuDraw();
  });
  // Shift+click moves a stack in or out; anything dropped outside the window falls to the ground.
  r.addEventListener('click', e => {
    const t = e.shiftKey && e.target.closest('[data-item], .slot[draggable]'); if (!t) return;
    e.preventDefault(); e.stopPropagation(); itemMenuShift(t.dataset.item ? { item: t.dataset.item, src: t.dataset.src, n: Number(t.dataset.n) || 1 } : { zone: Number(t.dataset.zone) });
  }, true);
  document.addEventListener('dragover', e => { if (itemMenu.drag && !e.target.closest('#imenu')) e.preventDefault(); });
  document.addEventListener('drop', e => { const d = itemMenu.drag; if (!d || e.target.closest('#imenu')) return; e.preventDefault(); itemMenu.drag = null; itemMenuOut(d); });
  const cv = r.querySelector('.cv');
  cv.addEventListener('click', e => {
    const rec = pieceList.get(itemMenu.id), u = e.target.closest('[data-unlink]'), b = e.target.closest('button');
    if (rec && u) { linkDrop(rec, entByRef(Number(u.dataset.unlink))); itemMenuDraw(); return; }
    if (!rec || !b) return;
    if (b.dataset.xn) { if (rec.brain || pieceBrain(rec)) rec.brain.runAt(+b.dataset.xn, b.dataset.xp); }
    else if (b.dataset.use) zonePress(rec, +b.dataset.use, 'player');
  });
  // An exposed value typed in: a card's setting on the piece's graph, or a joint's Min or Max.
  cv.addEventListener('change', e => {
    const rec = pieceList.get(itemMenu.id), t = e.target, d = t.dataset; if (!rec) return;
    const v = parseFloat(t.value);
    if (d.jx != null) {
      const j = (rec.joints || []).find(x => x.name === d.jx);
      if (j && Number.isFinite(v)) { const lim = ((j.limits || [])[turnAxis(j)] || [-180, 180]).slice(), end = +d.end; lim[end] = Math.max(-180, Math.min(180, Math.round(v))); if (lim[0] > lim[1]) lim[end ? 0 : 1] = lim[end]; jointLimitsSet(rec, j.name, lim); }
    } else if (d.xk != null && rec.brain) {
      const n = rec.brain.graph.pages.flatMap(p => p.nodes).find(x => x.id === +d.xn), s = n && setsOf(n).find(x => x.key === d.xk);
      if (n && s) n.set[d.xk] = typeof s.def === 'number' ? (Number.isFinite(v) ? v : s.def) : t.value;
    }
    itemMenuDraw();
  });
}
// Open on a piece, or shut (null): the mouse let go while it is open, taken back after.
function itemMenuOpen(rec) {
  if (!itemMenu.root) itemMenuBuild();
  const was = itemMenuShown();
  itemMenu.id = rec ? rec.id : null; itemMenu.q = ''; itemMenu.drag = null; itemMenu.root.querySelector('input').value = '';
  itemMenu.root.hidden = !rec; document.getElementById('imTip').hidden = true;
  if (rec) { if (lockedEl()) lockLet(); itemMenuDraw(); }
  else if (was) backToGame();
  return !!rec;
}
// A clip's last key for a joint, and whether the piece's pose is there now.
const clipEnd = (c, j) => { const k = c.keys && c.keys[j]; return k && k.length ? k[k.length - 1].v : null; };
const atEnd = (c, j, pose) => { const v = clipEnd(c, j), p = (pose && pose[j]) || [0, 0, 0]; return !!v && v.every((d, i) => Math.round(d) === Math.round(p[i] || 0)); };
// The axis a joint turns on: the first whose limits are not shut.
const turnAxis = j => { const l = j.limits || []; const i = [0, 1, 2].find(a => l[a] && l[a][0] !== l[a][1]); return i == null ? 0 : i; };
// The bag as Body and Packs, searched: its cells and its foot, for the item menu and the BAG window.
function storeSide(q) {
  const hit = name => !q || ((itemLook(name) || {}).label || '').toLowerCase().includes(q);
  const cell = (name, n) => { const L = itemLook(name); return '<i draggable="true" data-item="' + escHtml(name) + '" data-src="bag" data-n="' + n + '" data-tip="' + escHtml(L.label) + '"' + (hit(name) ? '' : ' class="dim"') + ' style="background-image:url(' + L.icon + ')">' + (n > 1 ? '<b>' + n + '</b>' : '') + '</i>'; };
  const stacks = bagStacks(), groups = storeGroups(), room = groups.reduce((n, g) => n + g.size, 0), laid = storeLaid(stacks);
  // A pack with a kind marks its empty slots, named in their tip.
  const cells = x => x.list.map(s => cell(s.item, s.n)).join('') + ('<i class="empty' + (x.takes ? ' kind" data-tip="' + escHtml(x.name + ', ' + x.takes) : '') + '"></i>').repeat(Math.max(0, x.size - x.list.length));
  const side = groups.map(g => { const mine = laid.filter(x => x.group === g.name), n = mine.reduce((k, x) => k + x.list.length, 0);
    return '<div class="sh">' + escHtml(g.name) + '<span>' + n + ' / ' + g.size + '</span></div><div class="g6">' + mine.map(cells).join('') + '</div>'; }).join('');
  return { side, foot: q ? stacks.filter(s => hit(s.item)).length + ' found' : Math.min(stacks.length, room) + ' / ' + room };
}
function itemMenuDraw(only) {
  const m = itemMenu, r = m.root; if (!r || r.hidden || (only && only.id !== m.id)) return;
  const rec = pieceList.get(m.id); if (!rec) { itemMenuOpen(null); return; }
  r.querySelector('.tt').innerHTML = entHtml(rec);
  r.querySelector('[data-tab="all"]').hidden = !isCreative(); if (!isCreative()) m.tab = 'bag';
  for (const t of r.querySelectorAll('[data-tab]')) t.classList.toggle('on', t.dataset.tab === m.tab);
  const q = m.q, hit = name => !q || ((itemLook(name) || {}).label || '').toLowerCase().includes(q);
  const cell = (name, n, src) => { const L = itemLook(name); return '<i draggable="true" data-item="' + escHtml(name) + '" data-src="' + src + '" data-n="' + n + '" data-tip="' + escHtml(L.label) + '"' + (hit(name) ? '' : ' class="dim"') + ' style="background-image:url(' + L.icon + ')">' + (n > 1 ? '<b>' + n + '</b>' : '') + '</i>'; };
  let side = '', foot = '';
  if (m.tab === 'bag') ({ side, foot } = storeSide(q));
  else {
    const all = blocks.list.filter(b => b.faces && !b.hidden).map(b => b.name);
    side = '<div class="g6">' + all.map(n => cell(n, 1, 'all').replace('data-n="1"', 'data-n="' + stackSize(n) + '"')).join('') + '</div>';
    foot = q ? all.filter(hit).length + ' found' : all.length + ' blocks';
  }
  r.querySelector('.sl').innerHTML = side; r.querySelector('.ft').textContent = foot;
  const ed = editorInHand(), parts = [], clips = clipsOf(rec.kind);
  rec.zones.forEach((z, i) => {
    if (z.hidden) return;
    if (z.kind === 'place') {
      const it = rec.items[i], L = it ? itemLook(it) : null;
      parts.push('<div class="pt"><div class="ph place"><b>' + escHtml(zoneName(z, i)) + '</b><span>1 slot</span></div><div class="pb"><i class="slot" data-zone="' + i + '"'
        + (L ? ' draggable="true" data-tip="' + escHtml(L.label) + '" style="background-image:url(' + L.icon + ')"' : '') + '></i>' + (L ? '<span>' + escHtml(L.label) + '</span>' : '') + '</div></div>');
    } else if (z.kind === 'use') parts.push('<div class="pt"><div class="ph use"><b>' + escHtml(zoneName(z, i)) + '</b></div><div class="pb"><button data-use="' + i + '">Press</button></div></div>');
  });
  // Only what was exposed, nothing by itself: a card's value marked by its i dot, a joint's Min or Max marked in the
  // blueprint's Joint panel. A Branch's If is one toggle naming what a right click would do next; a Play animation or
  // Go to state its own button; an option its way out. Cards gathered under the joint a clip moves, else a title.
  const groups = new Map(), put = (head, html) => { if (!groups.has(head)) groups.set(head, []); groups.get(head).push(html); };
  const brain = rec.brain || pieceBrain(rec), joints = rec.joints || [];
  const moves = clip => { const c = clips.find(x => x.name === clip); return c ? joints.filter(j => clipEnd(c, j.name)) : []; };
  for (const p of (brain && brain.graph.pages) || []) for (const n of p.nodes) for (const k of n.exp || []) {
    const def = NODES[n.type]; if (!def) continue;
    if (n.type === 'branch' || n.type === 'play' || n.type === 'gostate') {
      const pin = n.type === 'branch' && /^opt\d+$/.test(k) ? k : null, to = brain.peek(n.id, pin), clip = to && to.clip, js = clip ? moves(clip) : [];
      const c = clip && clips.find(x => x.name === clip), lit = n.type === 'play' && c && js.length && js.every(j => atEnd(c, j.name, rec.pose));
      const head = js.length ? capFirst(js[0].name) : n.type === 'gostate' && n.set.piece ? n.set.piece : def.title;
      put(head, '<button data-xn="' + n.id + '"' + (pin ? ' data-xp="' + pin + '"' : '') + (lit ? ' class="on"' : '') + '>' + escHtml(capFirst(String((to && (to.clip || to.state)) || def.title))) + '</button>');
    } else {
      const s = setsOf(n).find(x => x.key === k); if (!s) continue;
      put(def.title, '<span class="xl">' + escHtml(k) + '</span><input data-xn="' + n.id + '" data-xk="' + escHtml(k) + '" value="' + escHtml(String(n.set[k] != null ? n.set[k] : s.def)) + '" spellcheck="false">');
    }
  }
  for (const j of joints) for (const [end, k] of [[0, 'min'], [1, 'max']]) if ((j.exp || []).includes(k))
    put(capFirst(j.name), '<span class="xl">' + capFirst(k) + '</span><input data-jx="' + escHtml(j.name) + '" data-end="' + end + '" value="' + ((j.limits || [])[turnAxis(j)] || [-180, 180])[end] + '\u00b0" spellcheck="false">');
  for (const [head, rows] of groups) {
    const j = joints.find(x => capFirst(x.name) === head), lit = j && clips.find(c => clipEnd(c, j.name) && atEnd(c, j.name, rec.pose));
    parts.push('<div class="pt"><div class="ph joint"><b>' + escHtml(head) + '</b><span>' + (lit ? escHtml(lit.name) : '') + '</span></div><div class="pb">' + rows.join('') + '</div></div>');
  }
  if (ed) {
    const ls = linksOf(rec);
    parts.push('<div class="pt"><div class="ph link"><b>Connected</b><span>' + ls.length + '</span></div><div class="pb lks">'
      + ls.map(o => '<div class="lk">' + entHtml(o) + '<span class="ux" data-unlink="' + o.refId + '">x</span></div>').join('') + '</div></div>');
  }
  r.querySelector('.cv').innerHTML = parts.join('');
}
// An item dragged onto a slot: from the bag one of it used, given back if the slot refuses it; from All blocks, in
// Creative only, as many as wanted.
function itemMenuPut(zone, item, src) {
  const rec = pieceList.get(itemMenu.id); if (!rec) return false;
  if (src !== 'bag') return isCreative() && pieceItemPut(rec.id, zone, item, 'player');
  const k = bag.findIndex(c => c.item === item); if (k < 0) return false;
  const [kept] = bag.splice(k, 1);
  if (pieceItemPut(rec.id, zone, item, 'player')) return true;
  bag.splice(k, 0, kept); return false;
}
// Shift+click: a stack from the side into the piece's free shown slots that take it, as many as fit; a slot's item
// back into the bag. Returns how many moved.
function itemMenuShift(d) {
  const rec = pieceList.get(itemMenu.id); if (!rec) return 0;
  let moved = 0;
  if (d.zone != null) moved = pieceItemTake(rec.id, d.zone, 'player', 'bag') ? 1 : 0;
  else rec.zones.forEach((z, i) => { if (moved < (d.n || 1) && z.kind === 'place' && !z.hidden && !rec.items[i] && itemMenuPut(i, d.item, d.src)) moved++; });
  itemMenuDraw(); return moved;
}
// Dragged out of the window: a slot's item, or a bag stack whole, on the ground two cells ahead of the player, lying a
// moment before it is picked up again. All blocks drops nothing.
function itemMenuOut(d) {
  const rec = pieceList.get(itemMenu.id), at = [Math.floor(player.pos.x - Math.sin(player.yaw) * 2), Math.floor(player.pos.y + 1), Math.floor(player.pos.z - Math.cos(player.yaw) * 2)];
  let n = 0;
  if (d.zone != null) n = rec && pieceItemTake(rec.id, d.zone, 'player', at) ? 1 : 0;
  else if (d.src === 'bag') {
    for (let i = bag.length - 1; i >= 0 && n < (d.n || 1); i--) if (bag[i].item === d.item) { bag.splice(i, 1); n++; }
    if (n) layLoot(d.item, 'you', at, n, LOOT_WAIT);
  }
  itemMenuDraw(); return n;
}
// A joint's clip played from its menu; an open flag on its graph kept with it, as Interact keeps it.
function itemMenuClip(rec, name) {
  if (!piecePlay(rec.id, name)) return false;
  if (rec.brain && rec.brain.vars.has('open') && (name === 'open' || name === 'close')) rec.brain.setVar('open', name === 'open');
  return true;
}
// A joint's Min and Max on the axis it turns on, as its exposed values on the item menu set them.
function jointLimitsSet(rec, name, lim) {
  const j = (rec.joints || []).find(j => j.name === name); if (!j) return false;
  j.limits = (j.limits || [[-180, 180], [-180, 180], [-180, 180]]).map(l => l.slice()); j.limits[turnAxis(j)] = lim.slice(); return true;
}
// Saved with the world: the records without what runs (brains, the swing in play, finished at once); a part standing
// apart kept as its cells.
function piecesSaved() {
  for (const rec of pieceList.values()) if (rec.playing) pieceSettle(rec);
  return [...pieceList.values()].map(r => ({ id: r.id, name: r.name, ref: r.ref, refId: r.refId, label: r.label || '', links: r.links || [], graph: r.graph || null, origin: r.origin, q: r.q, size: r.size, joints: r.joints, zones: r.zones, slots: r.slots || [], held: r.held || {}, cells: r.cells, bits: r.bits, pose: r.pose, items: r.items, clamps: r.clamps || null, locks: r.locks || null,
    standing: r.standing ? r.standing.lifted.map(l => ({ from: l.c.from, part: l.c.part, rest: l.rest, block: l.b !== AIR ? blocks.list[l.b].name : null, grid: l.grid ? Array.from(l.grid) : null, rides: !!l.rides, zone: l.zone })) : null }));
}
function piecesLoad(list, next, mats) {
  for (const rec of [...pieceList.values()]) pieceForget(rec);
  entities.next = 1;
  pieceAt.clear();
  for (let r of Array.isArray(list) ? list : []) {
    if (!r || !Array.isArray(r.cells) || !Array.isArray(r.origin)) continue;
    r = clone(r); slotsOf(r); if (mats) bitsMaterials({ bits: r.bits, materials: mats });
    const rec = Object.assign({ pose: {}, items: {}, joints: [], zones: [], bits: [], slots: [], held: {} }, clone(r), { kind: pieceKind(r.name), standing: null });
    if (Array.isArray(r.standing)) {
      const lifted = r.standing.map(s => ({ c: { from: s.from, part: s.part }, rest: s.rest, b: s.block && blocks.byName[s.block] ? blocks.byName[s.block].id : AIR, grid: s.grid ? materialsIn(Uint32Array.from(s.grid), mats, knownMaterial) : null, rides: s.rides, zone: s.zone }));
      rec.standing = Object.assign(pieceRig(rec, lifted, rec.pose), { lifted });
    }
    if (!rec.ref) rec.ref = refFor(rec.name);
    pieceIds = Math.max(pieceIds, rec.id); pieceList.set(rec.id, rec); pieceIndex(rec); entNew(rec); pieceBrain(rec);
  }
  entities.next = Math.max(entities.next, Number(next) || 1);
}

// The piece tools in the blueprint world: joints (each an O and the cells past it) and zones painted on faces, the
// way R faces giving a zone's arrow. Kept in world places while there and in the blueprint's own when saved.
const pieceEdit = { on: false, tool: 'O', joint: '', zone: -1, slot: -1, group: new THREE.Group() };
scene.add(pieceEdit.group);
// The picks kept good (a joint still there, a zone of the tool's kind when painting zones), redrawn in the world and
// in the dock.
function pieceBar() {
  const js = bpWorld.joints || [], zs = bpWorld.zones || [];
  if (pieceEdit.joint && !js.some(j => j.name === pieceEdit.joint)) pieceEdit.joint = '';
  if (!pieceEdit.joint && js.length) pieceEdit.joint = js[0].name;
  const zk = pieceEdit.tool.toLowerCase();
  if (!zs[pieceEdit.zone] || (ZONE_COLOURS[zk] && zs[pieceEdit.zone].kind !== zk)) { const i = zs.findIndex(z => z.kind === zk); pieceEdit.zone = i >= 0 ? i : zs.length ? 0 : -1; }
  pieceDraw(); maker.jointsDrawn();
}
function pieceEditOn(on) {
  pieceEdit.on = on && bpWorld.on; pieceEdit.group.visible = pieceEdit.on;
  document.getElementById('bpPiece').classList.toggle('on', pieceEdit.on);
  if (pieceEdit.on) { maker.openJoints(jointsHost); pieceBar(); } else maker.closeJoints();
}
// The joints tools in the animation maker's dock (1889 A4): the blueprint's joints, parts and zones, and the piece's
// clips on a wire copy of it over its blocks.
const jointsHost = {
  kind: () => { const k = bpWorld.name ? pieceKind(bpWorld.name) : null; return k && pieceKinds.has(k) ? k : null; },
  figure(kind) {
    const body = makeBody(pieceSpec(pieceKinds.get(kind), null)), lo = bpLo() || [0, 0, 0];
    body.wire(true); body.solid(false); body.root.position.set(...lo); scene.add(body.root);
    return { walker: { heading: 0 }, body, anim: makeAnimator(body), gone() { scene.remove(body.root); } };
  },
  name: () => bpWorld.name || 'Blueprint',
  joints: () => (bpWorld.joints = bpWorld.joints || []),
  zones: () => (bpWorld.zones = bpWorld.zones || []),
  zoneName: (z, i) => zoneName(z, i), colour: kind => (ZONE_COLOURS[kind] != null ? '#' + new THREE.Color(ZONE_COLOURS[kind]).getHexString() : null), faces: FACES.map(F => F.f), reach: ZONE_REACH, takes: () => Object.keys(KITCHEN),
  get joint() { return pieceEdit.joint; }, get zone() { return pieceEdit.zone; }, get tool() { return pieceEdit.tool; },
  pick(what, v) { if (what === 'joint') pieceEdit.joint = v; else if (what === 'zone') pieceEdit.zone = v; else if (what === 'slot') pieceEdit.slot = v; else pieceEdit.tool = v; pieceBar(); },
  newJoint() { const js = this.joints(); let n = 1; while (js.some(j => j.name === 'joint ' + n)) n++; js.push({ name: 'joint ' + n, from: 'body', at: null, cells: [] }); pieceEdit.joint = 'joint ' + n; pieceEdit.tool = 'O'; pieceBar(); },
  renameJoint(to) {
    const js = this.joints(), n = to.trim().replace(/[^A-Za-z0-9 _-]/g, '').slice(0, 24), j = js.find(j => j.name === pieceEdit.joint);
    if (j && n && n !== 'body' && !js.some(k => k.name === n)) { for (const k of js) if (k.from === j.name) k.from = n; j.name = n; pieceEdit.joint = n; }
    pieceBar();
  },
  dropJoint() { bpWorld.joints = this.joints().filter(j => j.name !== pieceEdit.joint && j.from !== pieceEdit.joint); pieceEdit.joint = ''; pieceBar(); },
  slots: () => (bpWorld.slots = bpWorld.slots || []), get slot() { return pieceEdit.slot; },
  newSlot() { const ss = this.slots(); let n = 1; while (ss.some(s => s.name === 'Slot ' + n)) n++; ss.push({ name: 'Slot ' + n, size: 1 }); pieceEdit.slot = ss.length - 1; pieceBar(); },
  dropSlot() { this.slots().splice(pieceEdit.slot, 1); pieceEdit.slot = -1; pieceBar(); },
  itemKinds: () => [...new Set(items.filter(i => !i.bp).map(i => i.folder).concat(blocks.list.filter(b => b.faces && !b.hidden).map(b => b.folder)))].filter(Boolean),
  itemTypes: kind => items.filter(i => !i.bp && (!kind || i.folder === kind)).map(i => i.name).concat(blocks.list.filter(b => b.faces && !b.hidden && (!kind || b.folder === kind)).map(b => b.name)),
  changed() { pieceBar(); },
  back() { backToGame(); },
};
// A click with a tool, on what the crosshair points at: O on the nearest half block of the spot hit, a cell in or out
// of the joint, a face painted into or out of a zone of the tool's kind facing as R faces.
function pieceClick() {
  const hit = pointAt(); if (!hit) return true;
  const js = bpWorld.joints = bpWorld.joints || [], zs = bpWorld.zones = bpWorld.zones || [], cell = [hit.x, hit.y, hit.z];
  let j = js.find(j => j.name === pieceEdit.joint);
  if (!j && (pieceEdit.tool === 'O' || pieceEdit.tool === 'Cells')) { js.push(j = { name: 'joint ' + (js.length + 1), from: 'body', at: null, cells: [] }); pieceEdit.joint = j.name; }
  if (pieceEdit.tool === 'O') j.at = hit.bit.map(b => Math.round((b + 0.5) / BITS * 2) / 2);
  else if (pieceEdit.tool === 'Cells') {
    const i = j.cells.findIndex(c => c.join() === cell.join());
    if (i >= 0) j.cells.splice(i, 1); else { for (const k of js) k.cells = k.cells.filter(c => c.join() !== cell.join()); j.cells.push(cell); }
  } else {
    if (!hit.from) return true;
    const kind = pieceEdit.tool.toLowerCase(), d = hit.from.map((v, i) => v - cell[i]), face = FACES.findIndex(F => F.d.join() === d.join()), facing = quarterOf(state.facing);
    const has = zs.find(z => z.kind === kind && z.face === face && z.cells.some(c => c.join() === cell.join()));
    if (has) { has.cells = has.cells.filter(c => c.join() !== cell.join()); if (!has.cells.length) zs.splice(zs.indexOf(has), 1); }
    else {
      const to = zs.find(z => z.kind === kind && z.face === face && z.facing === facing);
      if (to) to.cells.push(cell); else zs.push(Object.assign({ kind, cells: [cell], face, facing }, kind === 'place' ? { takes: Object.keys(KITCHEN) } : {}));
      pieceEdit.zone = zs.indexOf(to || zs[zs.length - 1]);
    }
  }
  pieceBar(); return true;
}
// Drawn while the tools are on: the joints as a figure's O * on the blueprint, the picked joint's cells outlined, each
// zone's faces in its colour with its arrow, a hidden one fainter.
function pieceDraw() {
  const g = pieceEdit.group;
  for (const o of g.children.slice()) { g.remove(o); o.traverse(m => { if (m.geometry) m.geometry.dispose(); }); }
  if (!pieceEdit.on) return;
  const lo = bpLo(); if (!lo) return;
  const bp = blueprintOf(bpWorld.name);
  if (bp && bp.joints.length && !maker.jointsFigure()) { const body = makeBody(pieceSpec(bp, null)); body.wire(true); body.root.position.set(...lo); g.add(body.root); }
  const j = (bpWorld.joints || []).find(j => j.name === pieceEdit.joint);
  if (j) {
    const line = new THREE.LineBasicMaterial({ color: 0xffa01e, depthTest: false, transparent: true });
    for (const c of j.cells) { const e = new THREE.LineSegments(new THREE.EdgesGeometry(new THREE.BoxGeometry(1.02, 1.02, 1.02)), line); e.position.set(c[0] + 0.5, c[1] + 0.5, c[2] + 0.5); e.renderOrder = 9; g.add(e); }
  }
  for (const z of bpWorld.zones || []) {
    const F = FACES[z.face], col = new THREE.Color(ZONE_COLOURS[z.kind]), mat = new THREE.MeshBasicMaterial({ color: col, transparent: true, opacity: z.hidden ? 0.18 : 0.45, depthWrite: false, side: THREE.DoubleSide });
    for (const c of z.cells) {
      const q = new THREE.Mesh(new THREE.PlaneGeometry(0.9, 0.9), mat), mid = new THREE.Vector3(c[0] + 0.5 + F.d[0] * 0.51, c[1] + 0.5 + F.d[1] * 0.51, c[2] + 0.5 + F.d[2] * 0.51);
      q.position.copy(mid); q.lookAt(mid.clone().add(new THREE.Vector3(...F.d))); g.add(q);
      const a = new THREE.Vector3(...AHEAD[z.facing || 0]).multiplyScalar(0.35), arrow = new THREE.ArrowHelper(a.clone().normalize(), mid.clone().sub(a), 0.7, 0xffffff, 0.22, 0.16);
      arrow.line.material.depthTest = false; arrow.cone.material.depthTest = false; arrow.renderOrder = 10; g.add(arrow);
    }
  }
}
// The lowest corner of what is built in the blueprint world.
function bpLo() {
  const lo = [Infinity, Infinity, Infinity];
  for (const cell of world.built) { const p = cell.split(',').map(Number); if (world.get(...p) === blocks.byName.bp_floor.id) continue; for (let i = 0; i < 3; i++) lo[i] = Math.min(lo[i], p[i]); }
  return lo[0] === Infinity ? null : lo;
}
{
  const b = document.createElement('button'); b.textContent = 'Joints'; b.id = 'bpPiece';
  b.onclick = () => { pieceEditOn(!pieceEdit.on); backToGame(); };
  document.getElementById('bpbar').insertBefore(b, document.getElementById('bpLeave'));
  document.getElementById('bpLeave').addEventListener('click', () => pieceEditOn(false));
}
Object.assign(placer, {
  // Pieces: the sample oven with its door; a piece (a blueprint with joints, or a saved one's name) set down at a
  // lowest corner turned q quarters; the pieces set down; one used as if right clicked; a clip played on one; an item
  // put on a place zone; items given to the bag.
  pieceSample(name, ready) {
    const bp = ovenPiece(name || 'Oven'), kind = pieceKind(bp.name);
    if (ready) { pieceKnown(bp); clipSeeds.set(kind, clone(OVEN_CLIPS)); clipLib.delete(kind); stateSeeds.set(kind, clone(OVEN_STATES)); stateLib.delete(kind); if (!graphLib.has(bp.name)) attachGraph(ovenGraph(bp.name, kind)); }
    return bp;
  },
  piece(bp, x, y, z, q = 0) {
    const go = data => { if (!data) return null; const [w, h, d] = data.size, at = { q: q & 3, W: q & 1 ? d : w, h, D: q & 1 ? w : d, ox: x, oy: y, oz: z }; return layBlueprint(data, at, 'you') ? pieceIds : null; };
    if (typeof bp === 'string') { readFile('blueprints', safeName(bp), go); return true; }
    return go(bp);
  },
  pieces: () => [...pieceList.values()].map(r => ({ id: r.id, name: r.name, kind: r.kind, at: r.origin.slice(), turn: r.q, pose: clone(r.pose), playing: r.playing ? r.playing.clip : null, items: clone(r.items), cells: r.keys.slice() })),
  interact(x, y, z, by, face) { return pieceUse(x, y, z, by || 'her', face && face.length === 3 ? face : null); },
  piecePlay(id, clip) { return piecePlay(id, clip); },
  // Named states, amounts and several triggers (Medium 20): the samples made known (Curtains with their states, a Door,
  // a Panel whose graph sets the door named Door 1 to an amount, a Gate with a side door); a state gone to; an amount
  // set; a piece's own name; the Use card's names, or null when shut.
  stateSamples() {
    const out = {};
    for (const [bp, clips, states] of [[curtainsPiece(), [], CURTAIN_STATES], [doorPiece(), DOOR_CLIPS, []], [panelPiece(), [], []], [gatePiece(), GATE_CLIPS, GATE_STATES], [consolePiece(), [], []]]) {
      const kind = pieceKind(bp.name); pieceKnown(bp); clipSeeds.set(kind, clone(clips)); clipLib.delete(kind); stateSeeds.set(kind, clone(states)); stateLib.delete(kind); out[bp.name] = bp;
    }
    if (!graphLib.has('Panel')) attachGraph(panelGraph('Panel', pieceKind('Panel'), 'Door 1'));
    if (!graphLib.has('Console')) attachGraph(consoleGraph('Console', pieceKind('Console'), { curtains: 'Curtains 1', door: 'Door 1', gate: 'Gate 1' }));
    return out;
  },
  pieceState: (id, name) => pieceState(id, String(name)),
  pieceAmount: (id, joint, amount) => pieceAmount(id, String(joint), Number(amount)),
  pieceRef: id => (pieceList.has(id) ? pieceList.get(id).ref : null),
  useCard: () => (useCardShown() ? [...useCard.el.querySelectorAll('[data-use],[data-word]')].map(b => b.dataset.label) : null),
  // A Press zone's look now: how far its cap is in and whether it is lit and on.
  pressOf(id, zone) { const rec = pieceList.get(id), i = rec ? rec.zones.findIndex((z, k) => zoneName(z, k) === zone) : -1, p = i >= 0 && rec.presses && rec.presses[i]; return i < 0 ? null : { k: p ? p.k : 0, lit: !!(p && p.lit), on: !!(p && p.on) }; },
  pieceItem(id, zone, item, by) { return pieceItemPut(id, zone, item, by || 'her'); },
  // The item menu on the piece in a cell (null shuts it); an item put in a slot from the bag or All blocks, one taken
  // back into the bag, a backpack of n slots on (0 off), a worn thing holding n slots on its body (0 off), a carry
  // item of n slots taking its kind first (0 off).
  itemMenu(x, y, z) { if (x == null) return itemMenuOpen(null); const at = pieceItemAt(x, y, z), rec = at ? at.rec : pieceOfCell(x, y, z); return itemMenuOpen(rec); },
  itemMenuPut(zone, item, src) { const ok = itemMenuPut(zone, item, src || 'all'); itemMenuDraw(); return ok; },
  itemMenuTake(zone) { const ok = !!pieceItemTake(itemMenu.id, zone, 'player', 'bag'); itemMenuDraw(); return ok; },
  itemMenuTab(tab, q) { itemMenu.tab = tab === 'all' && isCreative() ? 'all' : 'bag'; itemMenu.q = (q || '').toLowerCase(); if (itemMenu.root) itemMenu.root.querySelector('input').value = q || ''; itemMenuDraw(); return true; },
  backpack(n) { state.backpack = Math.max(0, Math.round(n) || 0); itemMenuDraw(); return state.backpack; },
  clothing(name, n) { n = Math.max(0, Math.round(n) || 0); if (n && name) clothes.set(String(name), n); else clothes.delete(String(name)); itemMenuDraw(); return storeGroups().map(g => g.name); },
  carrying(name, n, takes) { n = Math.max(0, Math.round(n) || 0); if (n && name) carried.set(String(name), { size: n, takes: takes ? String(takes) : '' }); else carried.delete(String(name)); itemMenuDraw(); return storeGroups().map(g => g.name); },
  pieceTake(id, zone, by) { return pieceItemTake(id, zone, by || 'her'); },
  // A right click at a block's face with what the player holds; a kitchen item put in (or taken from) the hand.
  use(x, y, z, face) { const id = heldId(), it = id >= ITEM ? itemOf(id) : null, item = it && it.kitchen ? it.name : null; return pieceUse(x, y, z, 'player', face && face.length === 3 ? face : null, item, item != null && state.slot === HAND); },
  inHand(item) { return handHold(item && KITCHEN[item] ? item : null); },
  // The player stood on the ground at x, z; none given, the nearest spot whose 7 by 7 is dry and flat. Its own name,
  // so the stand that keeps a turn and a look is never replaced.
  standDry(x, z) {
    const water = blocks.byName.water.id, px = Math.floor(player.pos.x), pz = Math.floor(player.pos.z);
    const dry = (cx, cz) => { const y0 = world.spawn(cx, cz).y; for (let dx = -3; dx <= 3; dx++) for (let dz = -3; dz <= 3; dz++) { const s = world.spawn(cx + dx, cz + dz); if (s.y !== y0 || world.get(cx + dx, s.y, cz + dz) === water) return false; } return true; };
    let at = Number.isFinite(x) && Number.isFinite(z) ? [Math.floor(x), Math.floor(z)] : null;
    for (let r = 0; !at && r <= 36; r += 3) for (let i = -r; i <= r && !at; i += 3) for (const [cx, cz] of [[px + i, pz - r], [px + i, pz + r], [px - r, pz + i], [px + r, pz + i]]) if (!at && dry(cx, cz)) at = [cx, cz];
    if (!at) return null;
    const s = world.spawn(at[0], at[1]); player.pos.set(s.x, s.y, s.z); player.vel.set(0, 0, 0); keepChunks(true); drawMap();
    return placer.where();
  },
  // The player's view turned (degrees, as where() gives them).
  view(turn, look) { if (Number.isFinite(turn)) player.yaw = -turn * Math.PI / 180; if (Number.isFinite(look)) player.pitch = Math.max(-1.5, Math.min(1.5, look * Math.PI / 180)); return placer.where(); },
  give(item, n = 1, by) { if (!itemLook(item)) return 0; for (let i = 0; i < Math.max(1, Math.min(64, n | 0)); i++) bag.push({ item, by: by || 'you', at: Date.now() }); return placer.bag()[item]; },
  pieceTools(on, tool) { if (tool) pieceEdit.tool = tool; pieceEditOn(on !== false); return pieceEdit.on; },
  // Her body (or a body creature) on a piece's sit or lie zone: the clip for its words (or as asked) played to the end,
  // its seat or its back on the zone's spot, facing the zone's arrow; the clip's name. Back on its feet with seat null.
  sitOn(id, piece, zone, ask) {
    const c = creatureList.get(id); if (!c || c.walker.kind !== 'body') return false;
    if (piece == null) { c.anim.stop(0); c.seat = null; c.walker.place(c.walker.x, Math.floor(c.walker.y + 0.5), c.walker.z, c.walker.heading); return true; }
    const rec = pieceList.get(piece), zn = rec && rec.zones[zone]; if (!zn || (zn.kind !== 'sit' && zn.kind !== 'lie')) return false;
    const clip = seatClip(c, zn, zone, ask || {}); if (!clip) return false;
    const s = zoneSpot(pieceBp(rec), zn, rec.pose), at = pieceWorld(rec, s.at), ahead = TURNS[rec.q](s.ahead), heading = Math.atan2(ahead[0], ahead[2]);
    c.anim.play(clip, 0); c.anim.layers.get(0).t = clip.frames / (clip.fps || 12);
    c.walker.place(at[0], at[1], at[2], heading); c.anim.apply();
    const body = c.walker.body, part = zn.kind === 'sit' ? [body.parts.get(body.rootName)] : [body.root], box = new THREE.Box3();
    body.root.updateMatrixWorld(true);
    for (const o of part) o.traverse(m => { if (m.isMesh && body.solids.includes(m)) box.expandByObject(m); });
    const mid = box.getCenter(new THREE.Vector3());
    c.walker.place(at[0] + (at[0] - mid.x), at[1] + (at[1] - box.min.y), at[2] + (at[2] - mid.z), heading);
    c.anim.apply(); c.seat = { piece, zone, clip: clip.name };
    return clip.name;
  },
  // A piece (the sample if none) kept as a blueprint and stood in, its tools on, the player before its front.
  pieceEditor(bp) {
    const b = bp || ovenPiece(); writeFile('blueprints', safeName(b.name), b);
    enterBlueprint(b.name, () => { Object.assign(player.pos, { x: 2.3, z: 4.2 }); player.yaw = 0.5; player.pitch = -0.42; pieceEditOn(true); });
    return true;
  },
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
// A bit's material read back from a file by the file's own names list; the list then becomes this session's.
const knownMaterial = n => !!blocks.byName[n];
function bitsMaterials(d) {
  if (!d || !Array.isArray(d.materials)) return d;
  for (const b of Array.isArray(d.bits) ? d.bits : []) if (Array.isArray(b[4])) b[4] = Array.from(materialsIn(Uint32Array.from(b[4]), d.materials, knownMaterial));
  d.materials = materialsSaved(); return d;
}
// A kind's animations under its old name when none are saved under the new one.
const oldName = n => Object.keys(KIND_RENAMED).find(o => KIND_RENAMED[o] === n);
// A blueprint's kind and its Creatures near kind under an old name read as the new one.
addUpgrade(g => {
  let changed = false;
  if (g && KIND_RENAMED[g.kind]) { g.kind = kindNow(g.kind); changed = true; }
  for (const p of (g && g.pages) || []) for (const n of p.nodes) if (n.type === 'nearby' && n.set && KIND_RENAMED[n.set.kind]) { n.set.kind = kindNow(n.set.kind); changed = true; }
  return changed;
});
function readFile(kind, name, then) {
  if (kind === 'animations' && oldName(name)) { const was = then; then = d => (d ? was(d) : readFile(kind, oldName(name), was)); }
  if (kind === 'blueprints') { const was = then; then = d => was(bitsMaterials(d)); }
  if (!useHost()) { const f = (stored()[kind] || {})[name]; then(f ? f.data : null); return; }
  waitingFor.set(kind + '/' + name, then); tell({ did: 'read file', kind, name });
}
function writeFile(kind, name, data) {
  if (kind === 'blueprints' && data && Array.isArray(data.bits) && data.bits.length) data = Object.assign({}, data, { materials: materialsSaved() });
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
  pieceKnown(data);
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
  const data = { name, kind: kind ? safeName(kind) : 'Build', size: [hi[0] - lo[0] + 1, hi[1] - lo[1] + 1, hi[2] - lo[2] + 1], icon, version: 1, cells, bits };
  // The blueprint world's joints and zones, in the blueprint's own places, keeping only cells still built.
  if (!box && w === world && bpWorld.on) {
    const has = new Set(kept.map(k => k[0].join())), rel = c => [c[0] - lo[0], c[1] - lo[1], c[2] - lo[2]];
    data.joints = (bpWorld.joints || []).filter(j => j.at).map(j => ({ name: j.name, from: j.from || 'body', at: rel(j.at), cells: j.cells.filter(c => has.has(c.join())).map(rel), limits: j.limits,
      ...(j.kind && j.kind !== 'ball' ? { kind: j.kind, axis: j.axis } : {}), ...(j.stretch ? { stretch: j.stretch } : {}), ...(j.speed ? { speed: j.speed } : {}), ...(j.exp ? { exp: j.exp.slice() } : {}) }));
    if ((bpWorld.slots || []).length) data.slots = clone(bpWorld.slots);
    data.zones = (bpWorld.zones || []).map(z => Object.assign(clone(z), { cells: z.cells.filter(c => has.has(c.join())).map(rel) })).filter(z => z.cells.length);
  }
  return data;
}
// Quarter turns about up: facings 0 to 3 are fronts to +z, +x, -z, -x. A block's facing turned with its blueprint.
const quarterOf = f => { const d = TURNS[f]([0, 0, 1]); return d[1] ? 0 : d[2] > 0 ? 0 : d[0] > 0 ? 1 : d[2] < 0 ? 2 : 3; };
const sameV = (a, b) => a[0] === b[0] && a[1] === b[1] && a[2] === b[2];
const TURNED = [0, 1, 2, 3].map(q => Array.from({ length: WAYS }, (_, f) => {
  const x = TURNS[q](TURNS[f]([1, 0, 0])), y = TURNS[q](TURNS[f]([0, 1, 0]));
  return TURNS.findIndex(t => sameV(t([1, 0, 0]), x) && sameV(t([0, 1, 0]), y));
}));
// Three key pairs, each a quarter turn about one axis: up, across the view and along it, the last two snapped to the grid.
const TURN_KEYS = { upMore: ['up', 1], upLess: ['up', -1], acrossMore: ['across', 1], acrossLess: ['across', -1], alongMore: ['along', 1], alongLess: ['along', -1] };
function keyAxis(name, yaw) {
  if (name === 'up') return [0, 1, 0];
  const ahead = [-Math.sin(yaw), -Math.cos(yaw)], v = name === 'along' ? ahead : [-ahead[1], ahead[0]];
  return Math.abs(v[0]) >= Math.abs(v[1]) ? [Math.sign(v[0]), 0, 0] : [0, 0, Math.sign(v[1])];
}
// A vector a quarter turn about a grid axis, either way.
const quarterAbout = (a, d, v) => {
  const c = [a[1] * v[2] - a[2] * v[1], a[2] * v[0] - a[0] * v[2], a[0] * v[1] - a[1] * v[0]], k = a[0] * v[0] + a[1] * v[1] + a[2] * v[2];
  return [0, 1, 2].map(i => Math.round(c[i] * d + a[i] * k) + 0);
};
// The facing a quarter turn on from another, among the existing ways.
function turnAbout(f, a, d) {
  const x = quarterAbout(a, d, TURNS[f]([1, 0, 0])), y = quarterAbout(a, d, TURNS[f]([0, 1, 0])), even = v => v.map(n => Math.round(n) + 0);
  const g = TURNS.findIndex(t => sameV(even(t([1, 0, 0])), x) && sameV(even(t([0, 1, 0])), y));
  return g < 0 ? f : g;
}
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
    if (!bpWorld.on && ((bp.joints || []).length || (bp.zones || []).length || (bp.slots || []).length)) pieceLaid(bp, at);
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
    // Its joints and zones in the world's places while it is built on.
    const o = data ? [-Math.floor(data.size[0] / 2), FLOOR + 1, -Math.floor(data.size[2] / 2)] : [0, 0, 0], shifted = c => c.map((v, i) => v + o[i]);
    bpWorld.joints = data ? clone(data.joints || []).map(j => Object.assign(j, { at: j.at ? shifted(j.at) : null, cells: (j.cells || []).map(shifted) })) : [];
    bpWorld.slots = data ? clone(slotsOf(data)) : []; pieceEdit.slot = -1;
    bpWorld.zones = data ? clone(data.zones || []).map(z => Object.assign(z, { cells: (z.cells || []).map(shifted) })) : [];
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
  pieceKnown(data);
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

// The Creative switch and its parts, at the foot of the Saves side; the parts greyed while it is off.
function setCreative(part, on) {
  if (part === 'on') { try { if (on) localStorage.setItem('placer.creative', '1'); else localStorage.removeItem('placer.creative'); } catch (e) {} }
  else if (part in creative) { creative[part] = !!on; try { localStorage.setItem('placer.creativeParts', JSON.stringify(creative)); } catch (e) {} }
  else return;
  drawBars();
  const box = document.getElementById('creative'); if (box && box.parentNode) drawCreative(box.parentNode);
}
function drawCreative(side) {
  const box = document.getElementById('creative') || Object.assign(document.createElement('section'), { id: 'creative' }), on = isCreative();
  box.innerHTML = '';
  for (const [part, label] of [['on', 'Creative'], ['undo', 'Undo / redo'], ['zoop', 'Zoop'], ['fills', 'Fills']]) {
    const lit = part === 'on' ? on : creative[part], row = document.createElement('label');
    row.className = 'cr' + (part === 'on' ? ' main' : on ? '' : ' off'); row.dataset.part = part;
    row.innerHTML = '<span></span><i class="sw' + (lit ? ' on' : '') + '"></i>'; row.firstChild.textContent = label;
    row.onclick = e => { e.preventDefault(); setCreative(part, !lit); };
    box.appendChild(row);
  }
  side.appendChild(box);
}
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
  drawCreative(side);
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
  } else button('Load', true, name => { if (has(name)) readFile('exports', name, made => { if (!made || !made.pixels) return; made.by = 'you'; const i = saved.findIndex(s => s.name === made.name); if (i >= 0) saved[i] = made; else saved.push(made); const b = addBlock(made); if (!b) return; setHeld(b.id); drawBars(); tell({ did: 'save block', block: made }); toast('Loaded ' + made.label); }); });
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

// Settings in the Tab menu: Keybinds, each key by what it does, changed by a click and the next key pressed (Esc
// leaves it as it was), kept between visits; Skins history, how many days the looks history keeps a step.
const KEY_GROUPS = [
  ['Move', [['forward', 'Move forward'], ['back', 'Move back'], ['left', 'Move left'], ['right', 'Move right'], ['jump', 'Jump'], ['run', 'Run'], ['crouch', 'Crouch']]],
  ['Build', [['mode', 'Block, Fill or Clear'], ['turning', 'Turn on place'], ['undo', 'Undo'], ['redo', 'Redo'], ['editHere', 'Edit here']]],
  ['Turn', [['upMore', 'Turn up +'], ['upLess', 'Turn up -'], ['acrossMore', 'Turn across +'], ['acrossLess', 'Turn across -'], ['alongMore', 'Turn along +'], ['alongLess', 'Turn along -']]],
  ['Bar', [['hand', 'Hand']].concat([1, 2, 3, 4, 5, 6, 7, 8, 9].map(n => ['slot' + n, 'Slot ' + n]))],
  ['Windows', [['inventory', 'Inventory'], ['blocks', 'Blocks and saves'], ['blueprints', 'Blueprints']]]];
const settingsAt = { view: 'Keybinds', wait: null };
escHeld.now = () => !!settingsAt.wait && !document.getElementById('keysBody').hidden && !document.getElementById('blocks').hidden;
function keysSave() {
  const changed = {}; for (const k of Object.keys(KEY_DEFAULTS)) if (binds[k] !== KEY_DEFAULTS[k]) changed[k] = binds[k];
  try { if (Object.keys(changed).length) localStorage.setItem('placer.keys', JSON.stringify(changed)); else localStorage.removeItem('placer.keys'); } catch (e) {}
  drawBars();
}
// A key given to one thing: the thing that had it takes the old key, so no two share one.
function keyBind(what, code) {
  if (!(what in KEY_DEFAULTS) || !code) return false;
  const other = Object.keys(binds).find(k => k !== what && binds[k] === code); if (other) binds[other] = binds[what];
  binds[what] = code; keysSave(); return true;
}
function keysReset() { Object.assign(binds, KEY_DEFAULTS); settingsAt.wait = null; keysSave(); }
// The key pressed while a Keybinds row waits: bound to it, or with Esc nothing changed.
function keyWaiting(e) {
  if (!settingsAt.wait || document.getElementById('keysBody').hidden || document.getElementById('blocks').hidden) return false;
  e.preventDefault(); e.stopPropagation();
  if (e.code !== 'Escape') keyBind(settingsAt.wait, e.code);
  settingsAt.wait = null; drawSettings(); return true;
}
function drawSettings() {
  const side = document.getElementById('setKinds'), main = document.getElementById('setMain'); side.innerHTML = '';
  for (const v of ['Keybinds', 'Skins history']) { const d = document.createElement('div'); d.textContent = v; d.className = v === settingsAt.view ? 'sel' : ''; d.onclick = () => { settingsAt.view = v; settingsAt.wait = null; drawSettings(); }; side.appendChild(d); }
  if (settingsAt.view === 'Skins history') {
    main.innerHTML = '<div class="list keys keepdays"><div class="h"><span>SKINS HISTORY</span><span></span></div><div class="r"><span>Keep undo and redo for</span><span class="days"><input id="looksDays" spellcheck="false" value="' + looksDays() + '"><span>days</span></span></div></div>';
    const box = document.getElementById('looksDays');
    box.onchange = () => { const n = Math.round(Number(box.value)); if (n >= 1) try { localStorage.setItem('placer.looksDays', String(n)); } catch (e) {} box.value = looksDays(); };
    return;
  }
  main.innerHTML = KEY_GROUPS.map(([group, rows]) => '<div class="list keys"><div class="h"><span>' + group.toUpperCase() + '</span><span>KEY</span></div>'
    + rows.map(([what, label]) => '<div class="r"><span>' + escHtml(label) + '</span><span><button data-bind="' + what + '"' + (settingsAt.wait === what ? ' class="gold">Press a key' : '>' + escHtml(keyLabel(binds[what]))) + '</button></span></div>').join('') + '</div>').join('')
    + '<div class="foot"><button data-reset>Reset to default</button></div>';
  for (const b of main.querySelectorAll('[data-bind]')) b.onclick = () => { settingsAt.wait = settingsAt.wait === b.dataset.bind ? null : b.dataset.bind; drawSettings(); };
  main.querySelector('[data-reset]').onclick = () => { keysReset(); drawSettings(); };
}
// A creature kind's name on its tile: crystalRex as Crystal rex.
const creatureLabel = k => { const s = k.replace(/([a-z])([A-Z])/g, '$1 $2').toLowerCase(); return s.charAt(0).toUpperCase() + s.slice(1); };
// A creature from the Creatures folder set down where the player points, facing them, else ahead of them.
function creaturePlace(kind) {
  const hit = pointAt(), facing = (player.yaw * 180 / Math.PI) + 180;
  return hit ? placer.creature(kind, hit.x + 0.5, hit.z + 0.5, facing) ?? placer.creature(kind, undefined, undefined, facing) : placer.creature(kind, undefined, undefined, facing);
}
// Blocks window (Tab): every block and saved block, picked into the slot in use.
function openBlocks(show) {
  document.getElementById('blocks').hidden = !show; document.getElementById('dim').hidden = !show;
  if (show && lockedEl()) lockLet();
  if (!show) return;
  for (const t of document.querySelectorAll('#blockTabs span')) t.className = t.dataset.tab === (state.tab || 'all') ? 'on' : '';
  document.getElementById('blockBody').hidden = state.tab === 'saves' || state.tab === 'settings'; document.getElementById('savesBody').hidden = state.tab !== 'saves';
  document.getElementById('keysBody').hidden = state.tab !== 'settings';
  if (state.tab === 'saves') { drawSaves(); return; }
  if (state.tab === 'settings') { drawSettings(); return; }
  if (state.folder === 'Creatures' && !isCreative()) state.folder = 'All';
  const q = document.getElementById('search').value.toLowerCase();
  const folders = ['All', ...new Set(blocks.list.filter(b => b.faces && !b.hidden).map(b => b.folder)), ...items.filter(i => !i.bp && !i.food).map(i => i.folder), 'My blocks', 'Hers', 'Bag'].concat(isCreative() ? ['Creatures'] : []).filter((f, i, a) => a.indexOf(f) === i);
  const side = document.getElementById('folders'); side.innerHTML = '';
  for (const f of folders) { const d = document.createElement('div'); d.textContent = f; d.className = (state.folder || 'All') === f ? 'sel' : ''; d.onclick = () => { state.folder = f; openBlocks(true); }; side.appendChild(d); }
  const grid = document.getElementById('blockGrid'); grid.innerHTML = '';
  // In creative, every kind of creature, set down where the player points by a click.
  if (state.folder === 'Creatures') {
    for (const k of Object.keys(CREATURES)) {
      if (q && !creatureLabel(k).toLowerCase().includes(q)) continue;
      const d = document.createElement('div'); d.style.backgroundImage = 'url(' + creatureIcon(k) + ')'; d.innerHTML = '<span>' + escHtml(creatureLabel(k)) + '</span>'; d.dataset.creature = k;
      d.onclick = () => { openBlocks(false); backToGame(); creaturePlace(k); };
      grid.appendChild(d);
    }
    return;
  }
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
    if (it.bp || it.food || (state.folder && state.folder !== 'All' && it.folder !== state.folder) || (q && !it.label.toLowerCase().includes(q))) return;
    const d = document.createElement('div'); d.style.backgroundImage = 'url(' + it.icon + ')'; d.innerHTML = '<span>' + it.label + '</span>';
    if (heldId() === ITEM + i) d.className = 'on';
    d.onclick = () => { setHeld(ITEM + i); drawBars(); openBlocks(true); }; dragOf(d, ITEM + i);
    grid.appendChild(d);
  });
  if (state.folder === 'Bag') for (const [name, n] of Object.entries(placer.bag())) {
    const look = itemLook(name) || bagLook(name), d = document.createElement('div'); d.style.backgroundImage = 'url(' + look.icon + ')'; d.innerHTML = '<span>' + look.label + ' x' + n + '</span>';
    // A kitchen item or a food clicked in the bag goes into the hand, one held there before back into the bag.
    if (KITCHEN[name] || FOODS[name] != null) d.onclick = () => { const i = bag.findIndex(c => c.item === name); if (i < 0) return; bag.splice(i, 1); if (state.handItem != null) bag.push({ item: itemOf(state.handItem).name, by: 'you', at: Date.now() }); handHold(name); openBlocks(true); };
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
  // A cell holds a block in 16 bits: none made past the last id it can hold.
  if (!b && blocks.list.length > 0xffff) return null;
  if (!b) { b = { id: blocks.list.length, name: made.name }; blocks.list.push(b); blocks.byName[made.name] = b; }
  Object.assign(b, { label: made.label, folder: made.by === 'her' ? 'Hers' : 'My blocks', use: made.use, pixels: made.pixels, by: made.by, bits: made.bits && made.bits.length === BITS * BITS * BITS ? materialsIn(Uint32Array.from(made.bits), made.materials, knownMaterial) : null });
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
function editHere(hit = pointAt(), bits = false) {
  if (!hit) return false;
  const { x, y, z } = hit, cell = x + ',' + y + ',' + z, g = world.bits.get(cell), b = world.get(x, y, z), def = blocks.list[b];
  if (!g && (b === AIR || !def.faces || def.liquid || def.plant || def.marker)) return false;
  const grid = g ? g.slice() : bitsOf(b, world.facing.get(cell) || 0).slice();
  if (lockedEl()) lockLet();
  openPainter({ name: g ? 'bits_' + x + '_' + y + '_' + z : def.name, label: g ? 'Bits' : def.label || def.name, pixels: {}, bits: grid }, { x, y, z, was: grid }, bits);
  return true;
}
// Shift+right click with the colour bits tool opens it as the tool's own (bits): its colours are the tool's, and a Minimal view box swaps
// it for the small picker.
let bitsEdit = false, looks = null;
function openPainter(start, here = null, bits = false) {
  editing = here; bitsEdit = bits;
  document.getElementById('blocks').hidden = true; painterRoot.hidden = false; document.getElementById('dim').hidden = false;
  if (!painter) painter = new Painter(painterRoot, {
    recent: colours.recent, presets: colours.presets, built: () => { if (looks) looks.attach(); },
    close: () => { painterRoot.hidden = true; bitsEdit = false; if (editing) { editing = null; backToGame(); } else openBlocks(true); },
    save: (made, recent, presets) => {
      const fromBits = bitsEdit; bitsEdit = false;
      if (editing) {
        const { x, y, z, was } = editing, now = Array.from(painter.bits); editing = null;
        if (now.some((v, i) => v !== was[i])) placer.edit(x, y, z, now);
        painterRoot.hidden = true; backToGame(); return;
      }
      const i = saved.findIndex(s => s.name === made.name); if (i >= 0) saved[i] = made; else saved.push(made);
      made.primary = made.bits && made.bits.length === BITS * BITS * BITS ? primaryColour(made.bits, BITS) : undefined;
      if (made.bits) made.materials = materialsSaved();
      try { localStorage.setItem('placer.blocks', JSON.stringify(saved)); localStorage.setItem('placer.colours', JSON.stringify({ recent, presets })); } catch (e) {}
      const b = addBlock(made); if (!b) return; if (!fromBits) setHeld(b.id); drawBars(); tell({ did: 'save block', block: made });
      painterRoot.hidden = true; if (fromBits) backToGame(); else openBlocks(true);
    },
    export: made => tell({ did: 'export block', file: made.name + '.block.json', block: made })
  });
  if (!painter.bitsBox) {
    const used = painter.used.bind(painter); painter.used = c => { used(c); if (bitsEdit) quick.opts.picked(c); };
    const row = painterRoot.querySelector('[data-drag]').closest('.row'), box = document.createElement('label');
    box.className = 'chk'; box.innerHTML = '<input type="checkbox" data-minimal>Minimal view'; row.appendChild(box); painter.bitsBox = box;
    box.firstChild.onchange = () => { if (!box.firstChild.checked) return; quick.opts.flag('minimal', true); painterRoot.hidden = true; bitsEdit = false; editing = null; openQuick(); };
    // Opened from E on a block: Save to My blocks beside Save in place, as a new block of its own name.
    const keep = painterRoot.querySelector('[data-save]'), nb = document.createElement('button'); nb.dataset.savenew = ''; nb.textContent = 'Save to My blocks';
    nb.onclick = () => { const made = painter.result(), n = 'block_' + Date.now().toString().slice(-8); made.name = made.label = n; editing = null; painter.opts.save(made, painter.recent, painter.presets); };
    keep.parentNode.insertBefore(nb, keep); painter.bitsNew = nb;
  }
  painter.bitsBox.style.display = bits ? '' : 'none'; painter.bitsBox.firstChild.checked = false; painter.bitsNew.style.display = bits && here ? '' : 'none';
  const from = blocks.list[heldId()] || blocks.byName.planks;
  const name = start && start.pixels ? start.name : 'block_' + Date.now().toString().slice(-8);
  painterRoot.querySelector('[data-save]').textContent = editing ? 'Save in place' : 'Save to My blocks';
  // The window grows by the Looks drawer under it, as far as the screen lets it.
  if (!looks) looks = new LooksDrawer(painter, { url: picUrl, changed: d => painterRoot.style.setProperty('--lk', d.el.offsetHeight + 'px') });
  const lookFrom = start && start.pixels ? blocks.byName[start.name] : from;
  looks.show(lookFrom && lookFrom.faceFiles ? Object.values(lookFrom.faceFiles) : []);
  painter.load(start && start.pixels ? { name: start.name, label: start.label, use: start.use, by: start.by, pixels: start.pixels, bits: start.bits } : { name, label: name, from: (side, x, y) => { const pic = from.faces[side] || from.faces[SIDE_OF[side]]; const d = pic.getContext('2d').getImageData(x, y, 1, 1).data; return (d[0] << 16) | (d[1] << 8) | d[2]; } });
  painter.home();
  if (bits) painter.setColour(state.tool, true);
}
const quickRoot = document.getElementById('quick');
const quick = new QuickPick(quickRoot, {
  picked: c => { state.tool = c; state.toolMat = 0; try { localStorage.setItem('placer.tool', String(c)); } catch (e) {} const rec = (colours.recent || []).filter(x => x !== c); colours.recent = [c].concat(rec).slice(0, 12); try { localStorage.setItem('placer.colours', JSON.stringify(colours)); } catch (e) {} drawBars(); },
  close: () => { quickRoot.hidden = true; backToGame(); },
  flag: (name, on) => {
    if (on !== undefined) { state[name] = !!on; try { localStorage.setItem('placer.' + name, on ? '1' : '0'); } catch (e) {} }
    if (name === 'minimal' && on === false) { quickRoot.hidden = true; openBits(); }
    return state[name];
  }
});
state.minimal = localStorage.getItem('placer.minimal') === '1';
// Shift+right click with the colour bits tool: the full block editor on the block or bits pointed at, saved back in place, or a new
// block where nothing is; with Minimal view the small picker.
function openBits(hit = pointAt()) {
  if (state.minimal) return openQuick();
  if (lockedEl()) lockLet();
  if (!editHere(hit, true)) openPainter(null, null, true);
}
function openQuick() { if (lockedEl()) lockLet(); document.getElementById('dim').hidden = false; quick.open(state.tool, colours.recent || []); }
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
  else if (id >= ITEM && itemOf(id).kitchen) m = new THREE.Mesh(bitGeometry(itemGrid(itemOf(id).name), -0.5, -0.5, -0.5, () => true), bitMat);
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
const PICKAXE = /^(stone|cobble|flagstone|brick|brick_grey|glass|glass_clear|ice|oven|redstone|greystone_sand|obsidian|coral_brown|coral_orange|coral_skeleton)$|^(stone_|greystone_|redstone_(?!sand)|track_|cobble_)|^(andesite|basalt(_columnar)?|calcite(_grey|_orange)?|diorite|gabbro|geyserite|gneiss|granite_[a-z]+|limestone_[a-z]+|marble|mudstone|pumice|scoria|serpentine|shale|slate|soapstone|travertine(_yellow)?|tuff_[a-z]+)$/;
const AXE = /^(log|planks|wood_red|table|fence_wood|fence_stone|cactus)$|^(trunk_|leaves|needles_|planks_|bush_leaves|acacia_bush_leaves|blueberry_bush)/;
const SHOVEL = /^(grass|dirt|dirt_sand|sand|redsand|greysand|snow|gravel_dirt|redstone_sand|clay|dry_dirt|dry_grass)$|^(permafrost|litter_)/;
// Gems, crystal stones, metal ores, crystals, flowstones and glow stones take the pickaxe too, and come away whole.
const PICK_ALSO = new Set([...GEM_NAMES, 'crystal_yellow_block', ...CAVE_NAMES]);
function toolFor(b) { return !b || b.pixels ? null : PICKAXE.test(b.name) || PICK_ALSO.has(b.name) ? 'pickaxe' : AXE.test(b.name) ? 'axe' : SHOVEL.test(b.name) ? 'shovel' : null; }
// Breaking: a held press wears a block down and a click never takes it. By hand a whole break takes its tool's hand time
// times its hardness; its own tool takes that over the tool's strength, never under the least time.
const HAND_SECONDS = { pickaxe: 6, axe: 5, shovel: 2.5 }, HARD = { leaves: 0.2, glass: 0.3, glass_clear: 0.3, snow: 0.4, ice: 0.5, clay: 0.8, permafrost: 1.4, permafrost_stones: 1.4, permafrost_moss: 1.4, obsidian: 5 }, LEAST_SECONDS = 0.8;
// Strength: one for every tool until tools are made of materials.
const STRENGTH = 4;
const handSeconds = chain => HAND_SECONDS[chain.tool] * (chain.hard || 1);
const toolSeconds = (chain, tool) => Math.min(handSeconds(chain), Math.max(LEAST_SECONDS, handSeconds(chain) / STRENGTH));
// A lock's toughness from what its joint is built of: wood 1, stone 2, soft ground 0.5, each times its hardness; a
// joint of bits only takes its piece's blocks. A hit wears a lock by its force over this.
const TOUGH = { axe: 1, pickaxe: 2, shovel: 0.5 };
function lockTough(bp, joint) {
  const j = bp && (bp.joints || []).find(k => k.name === joint); if (!j) return 1;
  const own = new Set((j.cells || []).map(c => c.slice(0, 3).join())), named = (bp.cells || []).filter(c => c[3] && blocks.byName[c[3]]);
  const mine = named.filter(c => own.has(c.slice(0, 3).join())), use = mine.length ? mine : named; if (!use.length) return 1;
  const each = use.map(c => { const t = toolFor(blocks.byName[c[3]]); return (t ? TOUGH[t] : 0.5) * (HARD[c[3]] || 1); });
  return Math.round(each.reduce((a, b) => a + b, 0) / each.length * 100) / 100;
}
// A block's hardness by name, for whatever else reads it: its tool, its factor, its time by hand and with its tool; null
// for what clears at once.
function hardnessOf(name) {
  const b = blocks.byName[name], tool = toolFor(b); if (!tool) return null;
  const chain = { tool, hard: HARD[name] || 1 };
  return { tool, hard: chain.hard, hand: handSeconds(chain), seconds: toolSeconds(chain, tool) };
}
// Stages, each from its share of the whole, then nothing; any other block with a tool breaks whole, a log as a log.
const CHAINS = [
  { tool: 'pickaxe', stages: [['stone', 0], ['cobble', 0.3], ['gravel_dirt', 0.6]] },
  { tool: 'shovel', stages: [['grass', 0], ['dirt', 0.5]] }
];
// What a broken block gives by its matter: what always comes as [item, least, most], what may come as [item, least,
// most, chance], or with two chances, from fresh grass to fully grown. An item counts once it is drawn.
const ROCKY = [['rocks', 2, 4]], PARTS = {
  grass: [['dirt', 1, 1], ['seeds', 1, 1, 0.05, 0.25], ['flower', 1, 1, 0.02, 0.1]],
  dirt: [['dirt', 1, 1], ['worm', 1, 1, 0.05], ['small_stone', 1, 1, 0.1]], dirt_sand: [['dirt', 1, 1], ['worm', 1, 1, 0.05], ['small_stone', 1, 1, 0.1]],
  dirt_snow: [['dirt', 1, 1], ['snowball', 1, 1, 0.5]], sand: [['sand', 1, 1], ['shell', 1, 1, 0.03]],
  gravel_dirt: [['gravel_dirt', 1, 2], ['flint', 1, 1, 0.15]], snow: [['snowball', 2, 4]], ice: [['ice_shard', 1, 3]],
  stone: ROCKY, cobble: ROCKY, flagstone: ROCKY, greystone: ROCKY, redstone: ROCKY, cobble_desert: ROCKY, cobble_mossy: [['rocks', 2, 4], ['moss', 1, 1, 0.5]], fence_stone: [['rocks', 1, 3]],
  rock: [['rocks', 2, 4], ['flint', 1, 1, 0.1]], rock_moss: [['rocks', 2, 3], ['moss', 1, 1]], stone_dirt: [['rocks', 1, 2], ['dirt', 1, 1]],
  stone_grass: [['rocks', 1, 2], ['seeds', 1, 1, 0.1]], stone_snow: [['rocks', 1, 2], ['snowball', 1, 1]],
  stone_sand: [['sand', 1, 3], ['rocks', 1, 1]], redstone_sand: [['redsand', 1, 3], ['rocks', 1, 1]], greystone_sand: [['greysand', 1, 3], ['rocks', 1, 1]],
  leaves: [['stick', 1, 2], ['sapling', 1, 1, 0.1], ['apple', 1, 1, 0.03], ['leaf_litter', 1, 1, 0.25]],
  leaves_orange: [['stick', 1, 2], ['sapling', 1, 1, 0.1], ['leaf_litter', 1, 1, 0.25]],
  cactus: [['cactus', 1, 1], ['cactus_fruit', 1, 1, 0.1]], wheat4: [['wheat', 1, 2], ['seeds', 1, 2]],
  brick: [['loose_brick', 2, 4]], brick_grey: [['loose_brick', 2, 4]], glass: [['glass_shard', 2, 4]], glass_clear: [['glass_shard', 2, 4]],
  fence_wood: [['stick', 2, 3]], table: [['planks', 2, 3], ['stick', 1, 2]], oven: [['rocks', 3, 5], ['raw_iron', 1, 1, 0.2]]
};
PARTS.leaves_solid = PARTS.leaves; PARTS.leaves_orange_solid = PARTS.leaves_orange;
for (const n of ['log', 'trunk_white', 'trunk_mid']) PARTS[n] = [[n, 1, 1], ['bark', 1, 1, 0.2]];
for (const n of ['grass1', 'grass2', 'grass3', 'grass4', 'grass_brown', 'grass_tan']) PARTS[n] = [['seeds', 1, 1, 0.15, 0.5], ['flower', 1, 1, 0.05, 0.15], ['fibre', 1, 1, 0.3]];
for (const n of ['wheat1', 'wheat2', 'wheat3']) PARTS[n] = [['seeds', 1, 1]];
for (const n of ['mushroom_brown', 'mushroom_red', 'mushroom_tan']) PARTS[n] = [[n, 1, 1], ['spores', 1, 1, 0.1]];
for (const n of ['trunk_pine', 'trunk_jungle', 'trunk_acacia']) PARTS[n] = [[n, 1, 1], ['bark', 1, 1, 0.2]];
for (const n of ['leaves_aspen', 'leaves_jungle', 'leaves_acacia', 'needles_pine', 'bush_leaves', 'acacia_bush_leaves', 'blueberry_bush']) { PARTS[n] = PARTS.leaves_orange; HARD[n] = HARD.leaves; }
PARTS.blueberry_bush_ripe = [['stick', 1, 1], ['berries', 1, 3]]; HARD.blueberry_bush_ripe = HARD.leaves;
for (const n of ['fern1', 'fern2', 'fern3', 'marram1', 'marram2', 'marram3', 'jungle_grass']) PARTS[n] = [['seeds', 1, 1, 0.15, 0.5], ['fibre', 1, 1, 0.3]];
PARTS.dry_shrub = [['stick', 1, 2]]; PARTS.apple_hanging = [['apple', 1, 1]];
// Rocks break to rocks; the soft ones go sooner, the hard ones later.
for (const n of ROCK_NAMES) PARTS[n] = ROCKY;
Object.assign(HARD, { pumice: 0.6, scoria: 0.8, tuff_beige: 0.8, tuff_grey: 0.8, tuff_red: 0.8, marble: 1.2, granite_black: 1.3, granite_blue: 1.3, granite_gray: 1.3,
  granite_green: 1.3, granite_pink: 1.3, granite_red: 1.3, granite_white: 1.3, granite_yellow: 1.3, basalt: 1.3, basalt_columnar: 1.3, gneiss: 1.3, diorite: 1.3, gabbro: 1.3 });
for (const [ore, piece] of [['stone_coal', 'coal'], ['stone_iron', 'raw_iron'], ['stone_browniron', 'raw_browniron'], ['stone_gold', 'raw_gold'], ['stone_silver', 'raw_silver'], ['stone_diamond', 'diamond'], ['redstone_emerald', 'emerald'], ['greystone_ruby', 'ruby'], ['stone_copper', 'raw_copper'], ['stone_tin', 'raw_tin']])
  for (const n of [ore, ore + '_alt']) PARTS[n] = [['rocks', 1, 2], [piece, 1, 1]];
for (const n of ['track_straight', 'track_straight_alt', 'track_corner', 'track_corner_alt']) PARTS[n] = [['iron_bit', 1, 1], ['stick', 1, 1]];
// Grass's age, kept only for grass that can spread near where the player stays (grass.js), so its seeds and flowers
// come likelier the longer it has grown; all other grass counts as grown.
const grass = makeGrass(() => world);
let lootDice = Math.random;
function lootOf(name, cell, grown = name === 'grass' && cell ? grass.age(...cell.split(',').map(Number), wearClock) : 1) {
  const back = [name === 'grass' ? 'dirt' : name], row = picks.loot === 'B' && PARTS[name];
  const drawn = row ? row.filter(([item]) => catches[item] || blocks.byName[item]) : [];
  if (!drawn.length) return back;
  const out = [];
  for (const [item, least, most, low, high] of drawn) {
    if (low !== undefined && lootDice() >= (high === undefined ? low : low + (high - low) * grown)) continue;
    for (let n = least + Math.floor(lootDice() * (most - least + 1)); n > 0; n--) out.push(item);
  }
  return out;
}
// Settings: the wait before healing, the time a stage takes to heal (0 at once); a block left at a stage becomes it or
// keeps its first kind; bare hands at their own times, held to a stage ('floor'), or by kind: held on stone and harder;
// how near loot lying is taken.
const breakDefaults = { healAfter: 3, healTime: 0, left: 'becomes', hands: 'kind', regrow: 60, pickReach: 1.5 };
const breaking = Object.assign({}, breakDefaults, (() => { try { return JSON.parse(localStorage.getItem('placer.breaking') || '{}'); } catch (e) { return {}; } })());
const ownChains = new Map();
// Where a block stands: a chain it starts, or one reached from the kind it began as; a chain of one for any other with
// a tool, so dirt laid fresh breaks as dirt; none for what clears at once.
function stageOf(b, from) {
  for (const chain of CHAINS) { const i = chain.stages.findIndex(st => st[0] === b.name); if (i >= 0 && chain.stages[0][0] === (from || b.name)) return { chain, i }; }
  if (!toolFor(b)) return null;
  if (!ownChains.has(b.name)) ownChains.set(b.name, { tool: toolFor(b), stages: [[b.name, 0]], hard: HARD[b.name] || 1 });
  return { chain: ownChains.get(b.name), i: 0 };
}
// Worn cells: the kind the break began as, its chain and stage, how much of the whole is done, when it was last hit.
const wear = new Map(), regrow = new Map();
let wearClock = 0;
const wearEnd = r => (r.i + 1 < r.chain.stages.length ? r.chain.stages[r.i + 1][1] : 1);
const heldName = id => (id >= ITEM && itemOf(id) ? itemOf(id).name : null);
// Loot: lying where it broke, or straight into the bag with its count shown there a moment.
function dropOf(item, by, at) {
  if (at && picks.lands === 'A') { layLoot(item, by || 'you', at); return; }
  bag.push({ item, by: by || 'you', at: Date.now() }); tell({ did: 'drop', item, by: by || 'you' });
  if (at) flashCount(item, at);
}
// A short word drawn on the world, facing the view, over what is behind it.
function wordSprite(text) {
  const c = document.createElement('canvas'); c.width = 160; c.height = 32; const g = c.getContext('2d');
  g.font = 'bold 22px sans-serif'; g.textAlign = 'center'; g.textBaseline = 'middle'; g.lineWidth = 4; g.strokeStyle = '#000'; g.fillStyle = '#fff';
  g.strokeText(text, 80, 16); g.fillText(text, 80, 16);
  const s = new THREE.Sprite(new THREE.SpriteMaterial({ map: new THREE.CanvasTexture(c), depthTest: false, transparent: true }));
  s.scale.set(1, 0.2, 1); s.renderOrder = 13; return s;
}
function dropSprite(s) { if (!s) return; if (s.parent) s.parent.remove(s); s.material.map.dispose(); s.material.dispose(); }
// Loot lying in the world: a small turning picture of it that falls to what is under it. Loot of one kind within a block
// of the same gathers into one with its count, walls or not; walked within reach of, it goes in the bag.
const partShown = [], lying = [], lootMats = new Map(), lootPlane = new THREE.PlaneGeometry(0.4, 0.4), LIE = 0.25;
function lootMat(item) {
  if (!lootMats.has(item)) {
    const b = blocks.byName[item], src = b ? b.icon : catches[item] ? catches[item].icon : null, t = src ? new THREE.TextureLoader().load(src) : null;
    if (t) { t.magFilter = THREE.NearestFilter; t.colorSpace = THREE.SRGBColorSpace; }
    lootMats.set(item, new THREE.MeshBasicMaterial({ map: t, color: t ? 0xffffff : 0x999999, transparent: true, alphaTest: 0.1, side: THREE.DoubleSide }));
  }
  return lootMats.get(item);
}
// Part items: built in bits, their picture rendered from the bits at one fixed angle on a clear ground, and that
// picture made thick for when one lies in the world. Rendered again on asking.
const partsMade = new Map(), ICON_PX = 64, THICK_PX = 32;
let iconRenderer = null;
function partOf(name) {
  if (partsMade.has(name)) return partsMade.get(name);
  const grid = PART_ITEMS[name] && partGrid(name); if (!grid) return null;
  const framed = {}, made = { grid, icon: bitsPicture(grid, ICON_PX, undefined, framed) };
  // A drop the size of its own bits where its part asks, else the fixed size.
  made.thick = thickGeometry(bitsPicture(grid, ICON_PX, undefined, null, true), PART_ITEMS[name].asBits ? framed.span : 0.45);
  partsMade.set(name, made); return made;
}
const partIcon = grid => bitsPicture(grid);
// A part's placed bits and its drop side by side on a stone pad, the player set to look at them.
function partSide(name, part) {
  const x0 = Math.floor(player.pos.x) + 2, z = Math.floor(player.pos.z) + 3, y = world.spawn(x0, z).y;
  for (let dx = -2; dx <= 3; dx++) for (let dz = -4; dz <= 1; dz++) {
    for (let dy = 0; dy <= 2; dy++) placer.clear(x0 + dx, y + dy, z + dz, 'test');
    if (world.get(x0 + dx, y - 1, z + dz) !== blocks.byName.stone.id) { placer.clear(x0 + dx, y - 1, z + dz, 'test'); placer.place(x0 + dx, y - 1, z + dz, 'stone', 'test'); }
  }
  placer.fill(x0, y, z, Array.from(part.grid), 'test');
  layLoot(name, 'test', [x0 + 1, y, z]);
  const l = lying[lying.length - 1]; l.spinAt = 0; partShown.push([[x0, y, z], l]);
  for (const o of lying) if (o !== l) o.mesh.visible = false;
  // Two blocks back from the pair, looking along +z and a little down, so the stick's flat side faces the camera.
  Object.assign(player.pos, { x: x0 + 1, y, z: z - 2 }); player.vel.set(0, 0, 0); player.yaw = Math.PI; player.pitch = -20 * Math.PI / 180;
  return part.icon;
}
// Any 16 cubed grid of bits to a clear PNG (a data URL), px square, seen from the point given toward its middle and
// framed to the bits' own box.
// With out given, out.span is the width in blocks the picture covers.
// Flat draws the bits' own colours unlit, for a drop the world light shades once.
function bitsPicture(grid, px = ICON_PX, from = [1.2, 1.1, 2.2], out = null, flat = false) {
  if (!iconRenderer) { iconRenderer = new THREE.WebGLRenderer({ alpha: true, antialias: false, preserveDrawingBuffer: true }); iconRenderer.setPixelRatio(1); }
  iconRenderer.setSize(px, px, false); iconRenderer.setClearColor(0x000000, 0);
  const sc = new THREE.Scene(), mesh = new THREE.Mesh(bitGeometry(grid, -0.5, -0.5, -0.5, () => true), flat ? flatBitMat : bitMat);
  sc.add(mesh, new THREE.HemisphereLight(0xffffff, 0x556070, 1.4));
  const sun = new THREE.DirectionalLight(0xfff4e6, 1.3); sun.position.set(-1, 2, 1.5); sc.add(sun);
  // The fixed angle: from the front, a little to the right and above; framed to the bits' own box.
  const cam = new THREE.OrthographicCamera(-1, 1, 1, -1, 0.1, 10);
  cam.position.set(...from); cam.lookAt(0, 0, 0); cam.updateMatrixWorld();
  mesh.geometry.computeBoundingBox();
  const box = mesh.geometry.boundingBox, edge = new THREE.Box3();
  for (const x of [box.min.x, box.max.x]) for (const y of [box.min.y, box.max.y]) for (const z of [box.min.z, box.max.z]) edge.expandByPoint(new THREE.Vector3(x, y, z).applyMatrix4(cam.matrixWorldInverse));
  const half = Math.max(edge.max.x - edge.min.x, edge.max.y - edge.min.y) / 2 * 1.06, mx = (edge.max.x + edge.min.x) / 2, my = (edge.max.y + edge.min.y) / 2;
  Object.assign(cam, { left: mx - half, right: mx + half, top: my + half, bottom: my - half }); cam.updateProjectionMatrix();
  if (out) out.span = half * 2;
  iconRenderer.render(sc, cam);
  const url = iconRenderer.domElement.toDataURL('image/png');
  mesh.geometry.dispose();
  return url;
}
// A creature kind's tile picture for the Creatures folder: one of it standing, seen as the block tiles are, made once.
const creatureIcons = new Map();
function creatureIcon(kind, px = ICON_PX) {
  if (creatureIcons.has(kind)) return creatureIcons.get(kind);
  if (!iconRenderer) { iconRenderer = new THREE.WebGLRenderer({ alpha: true, antialias: false, preserveDrawingBuffer: true }); iconRenderer.setPixelRatio(1); }
  iconRenderer.setSize(px, px, false); iconRenderer.setClearColor(0x000000, 0);
  const w = makeFigure(kind), sc = new THREE.Scene(), sun = new THREE.DirectionalLight(0xfff4e6, 1.3);
  sc.add(w.body.root, new THREE.HemisphereLight(0xffffff, 0x556070, 1.4)); sun.position.set(-1, 2, 1.5); sc.add(sun);
  w.body.root.updateMatrixWorld(true);
  const box = new THREE.Box3().setFromObject(w.body.root), mid = box.getCenter(new THREE.Vector3()), size = box.getSize(new THREE.Vector3()).length() || 1;
  const cam = new THREE.OrthographicCamera(-1, 1, 1, -1, 0.01, size * 10);
  cam.position.copy(mid).add(new THREE.Vector3(1.2, 1.1, 2.2).normalize().multiplyScalar(size * 2)); cam.lookAt(mid); cam.updateMatrixWorld();
  const edge = new THREE.Box3();
  for (const x of [box.min.x, box.max.x]) for (const y of [box.min.y, box.max.y]) for (const z of [box.min.z, box.max.z]) edge.expandByPoint(new THREE.Vector3(x, y, z).applyMatrix4(cam.matrixWorldInverse));
  const half = Math.max(edge.max.x - edge.min.x, edge.max.y - edge.min.y) / 2 * 1.06, mx = (edge.max.x + edge.min.x) / 2, my = (edge.max.y + edge.min.y) / 2;
  Object.assign(cam, { left: mx - half, right: mx + half, top: my + half, bottom: my - half }); cam.updateProjectionMatrix();
  iconRenderer.render(sc, cam);
  const url = iconRenderer.domElement.toDataURL('image/png'); creatureIcons.set(kind, url);
  w.body.root.traverse(m => { if (m.geometry) m.geometry.dispose(); });
  return url;
}
function thickGeometry(url, size = 0.45) {
  const geo = new THREE.BufferGeometry(), img = new Image();
  img.onload = () => {
    const c = document.createElement('canvas'); c.width = c.height = THICK_PX; const g = c.getContext('2d', { willReadFrequently: true });
    g.imageSmoothingEnabled = false; g.drawImage(img, 0, 0, THICK_PX, THICK_PX);
    const made = thickPicture(g.getImageData(0, 0, THICK_PX, THICK_PX).data, THICK_PX, THICK_PX, size, 0.05);
    geo.setAttribute('position', new THREE.Float32BufferAttribute(made.pos, 3)); geo.setAttribute('normal', new THREE.Float32BufferAttribute(made.nor, 3));
    geo.setAttribute('color', new THREE.Float32BufferAttribute(made.col, 3)); geo.computeBoundingSphere();
  };
  img.src = url;
  return geo;
}
const thickMat = new THREE.MeshLambertMaterial({ vertexColors: true });
const lootMesh = item => { const part = PART_ITEMS[item] && partOf(item); return part ? new THREE.Mesh(part.thick, thickMat) : new THREE.Mesh(lootPlane, lootMat(item)); };
// Loot dropped from the item menu waits a moment before it can be picked up again.
const LOOT_WAIT = 2;
function layLoot(item, by, [x, y, z], n = 1, wait = 0) {
  const pos = new THREE.Vector3(x + 0.5, y + LIE, z + 0.5), near = lying.find(l => l.item === item && l.pos.distanceTo(pos) <= 1 + 1e-6);
  if (near) { near.n += n; near.wait = Math.max(near.wait || 0, wait); lyingCount(near); }
  else { const l = { item, by, n, wait, pos, mesh: lootMesh(item), tag: null }; l.mesh.position.copy(pos); scene.add(l.mesh); lying.push(l); if (n > 1) lyingCount(l); }
  tell({ did: 'drop', item, by, lies: true });
}
function lyingCount(l) { dropSprite(l.tag); l.tag = l.n > 1 ? wordSprite(String(l.n)) : null; if (l.tag) { l.tag.position.y = 0.35; l.mesh.add(l.tag); } }
function lyingGone(l) { const i = lying.indexOf(l); if (i >= 0) lying.splice(i, 1); dropSprite(l.tag); scene.remove(l.mesh); }
const stopsLoot = (x, y, z) => { const id = world.get(x, y, z), d = blocks.list[id]; return world.bits.has(x + ',' + y + ',' + z) || id !== AIR && !!d && !d.liquid && !d.marker && !d.plant; };
function lyingTick(dt) {
  for (const l of lying.slice()) {
    if (!lying.includes(l)) continue;
    l.mesh.rotation.y = l.spinAt === undefined ? l.mesh.rotation.y + dt * 2 : l.spinAt;
    const x = Math.floor(l.pos.x), z = Math.floor(l.pos.z), ny = l.pos.y - 6 * dt, c = Math.floor(ny - LIE);
    l.pos.y = stopsLoot(x, c, z) ? Math.max(ny, c + 1 + LIE) : ny;
    if (l.pos.y < -256) { lyingGone(l); continue; }
    l.mesh.position.copy(l.pos);
    const same = lying.find(o => o !== l && o.item === l.item && o.pos.distanceTo(l.pos) <= 1 + 1e-6);
    if (same) { same.n += l.n; same.wait = Math.max(same.wait || 0, l.wait || 0); lyingCount(same); lyingGone(l); continue; }
    if (l.wait > 0) { l.wait -= dt; continue; }
    const p = player.pos, near = Math.hypot(l.pos.x - p.x, l.pos.y - Math.max(p.y, Math.min(p.y + 1.7, l.pos.y)), l.pos.z - p.z);
    if (flight.on || near > breaking.pickReach) continue;
    for (let i = 0; i < l.n; i++) bag.push({ item: l.item, by: l.by, at: Date.now() });
    tell({ did: 'picked up', item: l.item, n: l.n, by: 'you' }); lyingGone(l);
  }
}
// Loot gone straight to the bag shows its count where it broke a moment, rising as it fades; more of the same adds on.
const flashes = [];
function flashCount(item, [x, y, z]) {
  const cell = x + ',' + y + ',' + z, label = (blocks.byName[item] || catches[item] || { label: item }).label;
  let f = flashes.find(o => o.cell === cell && o.item === item);
  if (f) { f.n++; dropSprite(f.s); } else { f = { cell, item, n: 0, y: y + 0.8 }; f.n = 1; flashes.push(f); }
  f.left = 1.2; f.s = wordSprite('+' + f.n + ' ' + label); f.s.position.set(x + 0.5, f.y, z + 0.5); scene.add(f.s);
}
function flashTick(dt) {
  for (const f of flashes.slice()) {
    f.left -= dt; f.y += dt * 0.4; f.s.position.y = f.y; f.s.material.opacity = Math.max(0, Math.min(1, f.left / 0.4));
    if (f.left <= 0) { dropSprite(f.s); flashes.splice(flashes.indexOf(f), 1); }
  }
}
function lootTick(dt) { lyingTick(dt); flashTick(dt); }
// A cell turned to its next stage as one step to undo, keeping which way it faces.
function stageCell(x, y, z, b, by) {
  return record([[x, y, z]], () => {
    const cell = x + ',' + y + ',' + z, f = world.facing.get(cell);
    if (!world.set(x, y, z, b.id, by)) return false;
    if (f) world.facing.set(cell, f);
    remesh(x, y, z); tell({ did: 'stage', x, y, z, block: b.name, by: by || 'you' }); return true;
  });
}
// Worn on: through a stage it becomes the next (with what that stage drops); through the last it is taken and gives its
// loot.
function wearOn(x, y, z, r, by) {
  const cell = x + ',' + y + ',' + z, stages = r.chain.stages;
  let did = 'worn';
  while (r.i + 1 < stages.length && r.done >= stages[r.i + 1][1] - 1e-9) {
    const to = blocks.byName[stages[r.i + 1][0]];
    if (!to || !stageCell(x, y, z, to, by)) break;
    r.i++; r.now = to.id; did = 'staged';
    if (r.chain.drops && r.chain.drops[r.i]) dropOf(r.chain.drops[r.i], by, [x, y, z]);
    if (to.name === 'dirt' && r.first === 'grass') regrow.set(cell, wearClock + breaking.regrow);
  }
  if (r.done < 1 - 1e-9) return did;
  hideWear(r); wear.delete(cell);
  if (!placer.clear(x, y, z, by)) return did;
  for (const item of lootOf(r.first, cell)) dropOf(item, by, [x, y, z]);
  fell(x, y, z, by);
  return 'taken';
}
// Felling (767): a natural tree's log taken brings the tree down, its other logs and the seed's own leaves within three
// blocks of its wood cleared into the bag, one step to undo. Leaves placed by hand stay.
const WOOD = /^(log|log_stripped|trunk_white|trunk_pine|trunk_jungle|trunk_acacia)$/, LEAFY = /^(leaves|needles_|apple_hanging$)/;
function fell(x, y, z, by) {
  if (world.flat) return 0;
  const col = world.column(x, z), seed = seedWorld();
  if (!col.tree || col.tree.shape === 'bush' || y <= col.top || y > col.top + col.tree.tall) return 0;
  const low = col.top + 1, high = col.top + col.tree.tall, cells = [];
  for (let ty = low; ty <= high; ty++) { const b = blocks.list[world.get(x, ty, z)]; if (b && WOOD.test(b.name)) cells.push([x, ty, z]); }
  for (let dx = -3; dx <= 3; dx++) for (let dz = -3; dz <= 3; dz++) for (let ty = low - 3; ty <= high + 3; ty++) {
    const away = Math.abs(dx) + Math.abs(dz) + Math.max(0, low - ty, ty - high), id = world.get(x + dx, ty, z + dz), b = blocks.list[id];
    if (away <= 3 && b && LEAFY.test(b.name) && seed.get(x + dx, ty, z + dz) === id) cells.push([x + dx, ty, z + dz]);
  }
  if (!cells.length) return 0;
  let logs = 0, leaves = 0;
  record(cells, () => {
    for (const [cx, cy, cz] of cells) {
      const name = blocks.list[world.get(cx, cy, cz)].name;
      if (!world.set(cx, cy, cz, AIR, by)) continue;
      remesh(cx, cy, cz); dropOf(name, by, [cx, cy, cz]);
      if (WOOD.test(name)) logs++; else leaves++;
    }
    return logs + leaves > 0;
  });
  tell({ did: 'fell', x, y, z, logs, leaves, by: by || 'you' });
  return logs + leaves;
}
// A cell worked dt seconds with what is held: 'taken', 'staged', 'worn', or null when nothing is there to break.
function wearCell(x, y, z, held, dt, by) {
  const cell = x + ',' + y + ',' + z, id = world.get(x, y, z), b = blocks.list[id];
  if (world.bits.has(cell)) return placer.clear(x, y, z, by) ? 'taken' : null;
  if (id === AIR || !b) return null;
  let r = wear.get(cell);
  if (!r || r.now !== id) {
    const st = stageOf(b);
    if (!st) { if (!placer.clear(x, y, z, by)) return null; if (!b.liquid && !b.marker) for (const item of lootOf(b.name, cell)) dropOf(item, by, [x, y, z]); return 'taken'; }
    if (world.floor(y)) return null;
    if (r) hideWear(r);
    r = { first: b.name, chain: st.chain, i: st.i, done: st.chain.stages[st.i][1], now: id, last: wearClock, mesh: null, design: 1 + Math.floor(Math.random() * CRACK_DESIGNS) };
    wear.set(cell, r);
  }
  const right = held === r.chain.tool || held === toolFor(b), secs = right ? toolSeconds(r.chain, held) : handSeconds(r.chain);
  const stuck = breaking.hands === 'floor' || breaking.hands === 'kind' && r.chain.tool === 'pickaxe' && (r.chain.hard || 1) >= 1;
  r.done = Math.min(!right && stuck ? wearEnd(r) - 1e-6 : 1, r.done + Math.max(0, dt) / secs);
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
// Wear shows on the block as cracks, more the less of its stage is left: one of the drawn designs, four steps each,
// taken at random as a block starts breaking and kept while it is worn.
const CRACK_DESIGNS = 20, crackLoader = new THREE.TextureLoader(), crackMats = new Map(), crackBox = new THREE.BoxGeometry(1.004, 1.004, 1.004);
function crackMat(design, level) {
  const key = design + ':' + level;
  if (!crackMats.has(key)) {
    const t = crackLoader.load(picUrl('cracks/crack_' + String(design).padStart(2, '0') + '_' + level + '.png'));
    t.magFilter = t.minFilter = THREE.NearestFilter; t.colorSpace = THREE.SRGBColorSpace;
    crackMats.set(key, new THREE.MeshBasicMaterial({ map: t, transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -2 }));
  }
  return crackMats.get(key);
}
function hideWear(r) { if (r.mesh) { scene.remove(r.mesh); r.mesh = null; } }
function showWear(cell, r, lost) {
  const level = lost <= 0.001 ? 0 : Math.min(4, 1 + Math.floor(lost * 4));
  if (!level) { hideWear(r); return; }
  if (!r.mesh) { const [x, y, z] = cell.split(',').map(Number); r.mesh = new THREE.Mesh(crackBox, crackMat(r.design, level)); r.mesh.renderOrder = 12; r.mesh.position.set(x + 0.5, y + 0.5, z + 0.5); scene.add(r.mesh); }
  r.mesh.material = crackMat(r.design, level);
}
// Each frame: cells left alone a while heal back toward their stage's start, never past it; grass broken to dirt grows
// back when its time comes.
function wearTick(dt) {
  wearClock += dt;
  grass.step(wearClock, { x: player.pos.x, y: player.pos.y, z: player.pos.z, flying: flight.on });
  for (const [cell, r] of wear) {
    const [x, y, z] = cell.split(',').map(Number), floor = r.chain.stages[r.i][1], end = wearEnd(r);
    if (world.get(x, y, z) !== r.now) { hideWear(r); wear.delete(cell); continue; }
    const resting = wearClock - r.last >= breaking.healAfter;
    if (resting && r.done > floor) r.done = breaking.healTime > 0 ? Math.max(floor, r.done - dt * (end - floor) / breaking.healTime) : floor;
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
    const [x, y, z] = String(cell).split(',').map(Number), id = world.get(x, y, z), b = blocks.list[id], st = b && stageOf(b, first);
    if (!st || !st.chain.stages.some(one => one[0] === first)) continue;
    wear.set(cell, { first, chain: st.chain, i: st.i, done: st.chain.stages[st.i][1], now: id, last: -Infinity, mesh: null, design: 1 + Math.floor(Math.random() * CRACK_DESIGNS) });
  }
}
function wearReset() { for (const r of wear.values()) hideWear(r); wear.clear(); regrow.clear(); for (const l of lying.slice()) lyingGone(l); }
// The left button held in Block mode: what the crosshair points at is worn each frame until it is let go.
const holdBreak = { on: false };
addEventListener('mouseup', e => { if (e.button === 0) holdBreak.on = false; });
document.addEventListener('pointerlockchange', () => { if (lockedEl() !== canvas) holdBreak.on = false; });
function holdTick(dt) {
  if (!holdBreak.on || lockedEl() !== canvas) return;
  const hit = pointAt(); if (hit) wearCell(hit.x, hit.y, hit.z, heldName(heldId()), dt, 'you');
}
// Drag with the colour bits tool (on from its Shift+right click menu) or the wand: pressed on a face, a rectangle on that face's layer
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
  if (!bitDrag || performance.now() - bitDrag.at < HOLD || !allows('zoop')) return;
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
// Plane grid (on from the Shift+right click menu): with the colour bits tool in hand, the 16 x 16 places for bits drawn on the face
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
  const hit = lockedEl() === canvas || params.has('still') ? pointAt() : null;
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
    ghostBit.material.color.setHex(colourFor(id, l[0], l[1], l[2]) & 0xffffff);
    ghostBit.visible = !bitDrag;
    if (id === TOOL && state.grid) placeGrid(hit);
  } else if (fillBlock() != null && hit.from) {
    cell = hit.from;
    const cells = fillCells(state.mode, cell[0], cell[1], cell[2]);
    showFillGhost(fillBlock(), cells);
  } else if (id !== TOOL && hit.from) {
    cell = hit.from;
    const lie = state.facing || (id >= 0 && blocks.list[id].footed ? footTurn([hit.x - cell[0], hit.y - cell[1], hit.z - cell[2]]) : 0);
    const g = ghostOf(id), axes = [0, 1, 2].map(i => new THREE.Vector3(...TURNS[lie]([i === 0 ? 1 : 0, i === 1 ? 1 : 0, i === 2 ? 1 : 0])));
    g.position.set(cell[0] + 0.5, cell[1] + 0.5, cell[2] + 0.5);
    g.quaternion.setFromRotationMatrix(new THREE.Matrix4().makeBasis(axes[0], axes[1], axes[2]));
    // A plant turns with the facing as a block does; a track only spins its picture on the floor.
    if (id >= 0 && blocks.list[id].plant && blocks.list[id].flat) g.quaternion.setFromAxisAngle(new THREE.Vector3(0, 1, 0), -(state.facing % 4) * Math.PI / 2);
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
  colourAt.mat = v ? v >>> 24 : 0;
  return v ? v & 0xffffff : null;
}
// What a bit placed here would be: the tool's colour, a piece's bit or a block's own bit there, as if the whole were placed.
function colourFor(id, bx, by, bz) {
  if (id === TOOL) return state.toolMat ? withMaterial(state.tool, state.toolMat) : state.tool;
  const grid = id <= -2 ? turnGrid(pieceOf(id).grid, state.facing) : bitsOf(id, state.facing);
  const v = grid[bitAt(bx, by, bz)] || grid.find(c => c);
  return v || state.colour;
}

// The spawner's step: off in the blueprint world, with still, and until a real key or click, so a page run by
// checks stays as it was.
let spawnWoke = false;
addEventListener('keydown', e => { if (e.isTrusted) spawnWoke = true; }, true);
addEventListener('mousedown', e => { if (e.isTrusted) spawnWoke = true; }, true);
function spawnTick(dt) { if (spawnWoke && !params.has('still') && !bpWorld.on) spawner.tick(dt, player.pos); }

// Creature spawning on a clock of its own, so a day passes in a moment: sites, kinds by ground, the due list, ranges,
// fish, made near and put away far, a den, kept with the world. Leaves the world and its creatures as they were.
function spawnChecks() {
  const wrong = [], T = { t: 1e12 }, S = SPAWN, seed = world.seed | 0, host = Object.assign(Object.create(spawnHost), { now: () => T.t });
  for (const [cell, gap, salt] of [[S.bigCell, S.bigGap, 21], [S.bossCell, S.bossGap, 31]]) {
    const pts = []; for (let a = -4; a < 4; a++) for (let b = -4; b < 4; b++) pts.push(siteOf(seed, salt, cell, gap, a, b));
    let least = Infinity; for (let i = 0; i < pts.length; i++) for (let j = i + 1; j < pts.length; j++) least = Math.min(least, Math.hypot(pts[i].x - pts[j].x, pts[i].z - pts[j].z));
    if (!(least >= gap)) wrong.push('sites ' + Math.round(least) + ' apart, under ' + gap);
  }
  // Rolls by a maker that only counts: each kind on its own ground or by its den, bosses only at their own den.
  const made = new Map(); let next = 1e6;
  const fake = Object.assign(Object.create(host), { place(kind, x, z) { const id = next++; made.set(id, { kind, x, z, heading: 0 }); return id; }, alive: id => made.has(id),
    at: id => made.get(id) || null, record: () => ({ hp: 3 }), putAway(id) { made.delete(id); return { hp: 3 }; }, build: cells => cells.flatMap(([x, y, z]) => [x, y, z]), free: () => true });
  const sp = makeSpawner(fake), zs = [];
  for (let a = 2; a < 6; a++) for (let b = 2; b < 6; b++) zs.push(sp.roll(a, b));
  for (const z of zs) {
    if (z.slots.filter(s => KINDS[s.kind].size === 's').length > 4) wrong.push('more than 4 small in zone ' + z.zx + ',' + z.zz);
    for (const s of z.slots) {
      const k = KINDS[s.kind], ok = k.den ? z.den && z.den.type === k.den && Math.hypot(s.x - z.den.x, s.z - z.den.z) <= 16 : k.lands.includes(habitatOf(world, Math.floor(s.x), Math.floor(s.z)));
      if (!ok) wrong.push(s.kind + ' off its ground at ' + Math.floor(s.x) + ',' + Math.floor(s.z));
    }
  }
  const z0 = zs.find(z => z.slots.length);
  if (!z0) wrong.push('nothing rolled over 16 zones');
  else {
    // Made near, killed, emptied for 10 to 40 minutes, refilled; every zone rerolled after a day.
    const s = z0.slots[0];
    sp.tick(1, { x: s.x + 1, z: s.z + 1 });
    if (s.id == null || !made.has(s.id)) wrong.push('not made near');
    else {
      made.delete(s.id); sp.tick(1, { x: s.x + 1, z: s.z + 1 });
      if (s.id != null || !(s.refill >= T.t + S.refillMin && s.refill <= T.t + S.refillMax)) wrong.push('gone not emptied for 10 to 40 minutes');
      T.t += S.refillMax + 1; sp.due(T.t);
      if (s.refill) wrong.push('not refilled');
    }
    const rolls = z0.rolls; T.t += S.reroll + 1; sp.due(T.t);
    if (z0.rolls !== rolls + 1) wrong.push('no reroll after a day');
    for (const [id, c] of made) if (Math.hypot(c.x - s.x, c.z - s.z) > S.live + 2) wrong.push('made ' + Math.round(Math.hypot(c.x - s.x, c.z - s.z)) + ' away');
  }
  // Standing, everything within 320; moving east, a zone 450 ahead but none 450 behind.
  const at = { x: 75, z: 75 }, still = sp.wanted(at, null).map(([a, b]) => a + ',' + b), going = sp.wanted(at, { x: 1, z: 0 }).map(([a, b]) => a + ',' + b);
  if (!still.includes('2,0') || still.includes('3,0') || !going.includes('3,0') || going.includes('-3,0')) wrong.push('ranges ' + still.length + ' ' + going.length);
  // Fish: every type a food in the bag with its own picture; each catch from its own water, the zone out after its
  // stock, back 10 to 40 minutes on.
  for (const type of Object.keys(FISH_TYPES)) if (bagLook(fishItem(type)).label !== FISH_TYPES[type].label || FOODS[fishItem(type)] !== 2 || !items.some(i => i.name === fishItem(type) && i.food && /^data:image/.test(i.icon))) wrong.push('fish item ' + type);
  let wx = null;
  for (let x = -1500; x <= 1500 && wx === null; x += 5) if (world.column(x, 0).top < SEA - 1) wx = x;
  if (wx === null) wrong.push('no water found for fish');
  else {
    const water = habitatOf(world, wx, 0), got = [];
    for (let i = 0; i < S.fishStock; i++) got.push(sp.fishFrom(wx + 0.5, 0.5));
    if (got.some(f => !f || !FISH_TYPES[f].waters.includes(water))) wrong.push('fish out of their water (' + water + ': ' + got.join(' ') + ')');
    if (sp.fishFrom(wx + 0.5, 0.5) !== null) wrong.push('not fished out after ' + S.fishStock);
    T.t += S.refillMax + 1; sp.due(T.t);
    if (!sp.fishFrom(wx + 0.5, 0.5)) wrong.push('fish not back');
  }
  // Real creatures: made near the player, put away far with their record, kept with the world and made again.
  const real = makeSpawner(host), px = Math.floor(player.pos.x / S.zone), pz = Math.floor(player.pos.z / S.zone);
  let zr = null, sr = null;
  for (let r = 0; r <= 2 && !sr; r++) for (let a = px - r; a <= px + r && !sr; a++) for (let b = pz - r; b <= pz + r && !sr; b++) { const z = real.roll(a, b); const s = z.slots.find(q => KINDS[q.kind].size === 's'); if (s) { zr = z; sr = s; } }
  if (!sr) wrong.push('no small creature rolled round the player');
  else {
    real.tick(1, { x: sr.x + 1, z: sr.z + 1 });
    const id = sr.id, c = id != null && creatureList.get(id);
    if (!c || c.walker.kind !== kindNow(sr.kind)) wrong.push('real ' + sr.kind + ' not made (' + sr.tries + ' tries)');
    else {
      c.hp = 1.5;
      real.tick(1, { x: sr.x + 1000, z: sr.z });
      if (creatureList.has(id) || sr.id != null || !sr.rec || sr.rec.hp !== 1.5) wrong.push('not put away with its record');
      const kept = JSON.parse(JSON.stringify(real.save())), again = makeSpawner(host); again.load(kept);
      const back = again.zones.get(zr.zx + ',' + zr.zz), s2 = back && back.slots.find(q => q.kind === sr.kind && Math.abs(q.x - sr.x) < 0.01);
      if (!s2 || !s2.rec || s2.rec.hp !== 1.5) wrong.push('not kept with the world');
      else { again.tick(1, { x: s2.x + 1, z: s2.z + 1 }); const c2 = s2.id != null && creatureList.get(s2.id); if (!c2 || c2.hp !== 1.5) wrong.push('not made again with its record'); }
      again.clear();
    }
  }
  real.clear();
  // A den: built from the world's blocks a little way from the start, not counted as built; then taken away.
  const was = new Map(), denHost = Object.assign(Object.create(host), { build(cells) { for (const [x, y, z] of cells) for (const yy of [y, y + 1]) { const k = x + ',' + yy + ',' + z; if (!was.has(k)) was.set(k, world.get(x, yy, z)); } return spawnHost.build.call(this, cells); } });
  const dens = makeSpawner(denHost); let den = null;
  for (let a = 1; a <= 6 && !den; a++) for (const type of Object.keys(DENS)) { den = dens.forceDen(a, 1, type); if (den) break; }
  if (!den) wrong.push('no den could stand in six zones');
  else {
    const cells = den.cells || [], kinds = new Set();
    for (let i = 0; i + 2 < cells.length; i += 3) { kinds.add(blocks.list[world.get(cells[i], cells[i + 1], cells[i + 2])].name); if (world.built.has(cells[i] + ',' + cells[i + 1] + ',' + cells[i + 2])) { wrong.push('den counted as built'); break; } }
    if (cells.length < 30 || kinds.has('air')) wrong.push(den.type + ' den of ' + cells.length / 3 + ' cells: ' + [...kinds].join(' '));
  }
  const back = [];
  for (const [k, id] of was) { const [x, y, z] = k.split(',').map(Number); world.set(x, y, z, id, 'test'); world.built.delete(k); back.push([x, y, z]); }
  if (back.length) remeshCells(back);
  spawnChecks.seen = Object.assign({}, real.seen, { dens: den ? den.type : null, zones: zs.length });
  return wrong;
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
// The way the fish pulls, as the key that fights it.
const FISH_KEYS = { W: 'forward', D: 'right', S: 'back', A: 'left' };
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
// Fish of every type counted together.
const fishIn = n => Object.keys(n).filter(k => k === 'fish' || (k.startsWith('fish_') && k !== 'fish_cooked')).reduce((a, k) => a + n[k], 0);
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
  const kind = spawner.fishFrom(fishing.at.x, fishing.at.z);
  if (kind === null) { toast('Fished out'); endFishing(); return; }
  fishing.kind = kind;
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
  const pressed = keys.has(binds[FISH_KEYS[fishing.dir]]);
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
  if (fishing.bar <= 0) { landCatch(fishing.kind ? fishItem(fishing.kind) : 'fish', 'you'); endFishing(); return; }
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
  if (keyWaiting(e)) return;
  if (useCardShown()) { if (e.code === 'Escape') useCardOpen(null); return; }
  if (rowMenuShown()) { if (e.code === 'Escape') rowMenuOpen(null); return; }
  if (wearing.shown()) { if (keyIs(e, 'inventory') && !e.repeat && document.activeElement.tagName !== 'INPUT') wearing.open(null); return; }
  if (!painterRoot.hidden || itemMenuShown()) return;
  if (maker.on) { maker.key(e); return; }
  // E opens the character screen over Blueprints or the Tab list too, unless a text field has the keys.
  if (keyIs(e, 'inventory') && !e.repeat && !typing() && (blueprinting.on || !document.getElementById('blocks').hidden)) { wearing.open('you'); return; }
  if (blueprinting.on) return;
  if (keyIs(e, 'blueprints') && !e.repeat && document.getElementById('blocks').hidden && quickRoot.hidden) { blueprinting.open(); return; }
  if (!quickRoot.hidden) { if (e.code === 'Escape' || keyIs(e, 'inventory')) { quickRoot.hidden = true; backToGame(); } return; }
  if (keyIs(e, 'blocks')) { e.preventDefault(); const show = document.getElementById('blocks').hidden; openBlocks(show); if (!show) backToGame(); return; }
  if (!document.getElementById('blocks').hidden) return;
  if (keyIs(e, 'inventory') && !e.repeat) { wearing.open('you'); return; }
  keys.add(e.code);
  if (keyIs(e, 'crouch') && !e.repeat) player.crouch = !player.crouch;
  if (keyIs(e, 'mode')) placer.mode(fillsNow() ? MODES[(MODES.indexOf(state.mode) + 1) % MODES.length] : 'block');
  if (keyIs(e, 'turning') && !e.repeat) { state.turning = !state.turning; drawBars(); }
  // A key pair turns the block in hand; with Shift, the block pointed at.
  const turnKey = Object.keys(TURN_KEYS).find(k => keyIs(e, k));
  if (turnKey) {
    e.preventDefault();
    const [name, d] = TURN_KEYS[turnKey], a = keyAxis(name, player.yaw);
    if (e.shiftKey) {
      const hit = lockedEl() === canvas ? pointAt() : null;
      if (hit) placer.turn(hit.x, hit.y, hit.z, turnAbout(world.facing.get(hit.x + ',' + hit.y + ',' + hit.z) || 0, a, d));
    } else { state.facing = turnAbout(state.facing, a, d); drawBars(); }
  }
  if (keyIs(e, 'undo') && allows('undo')) placer.undo();
  if (keyIs(e, 'redo') && allows('undo')) placer.redo();
  if (keyIs(e, 'editHere') && !e.repeat) editHere();
  for (let n = 1; n <= 9; n++) if (keyIs(e, 'slot' + n)) { state.slot = n - 1; drawBars(); }
  if (keyIs(e, 'hand')) { state.slot = HAND; drawBars(); }
});
addEventListener('keyup', e => keys.delete(e.code));
addEventListener('wheel', e => {
  if (itemMenuShown() || wearing.shown() || !document.getElementById('blocks').hidden || maker.on || blueprinting.on) return;
  const d = Math.sign(e.deltaY);
  // Turning holds the wheel to the facing until R again.
  if (state.turning && e.shiftKey) {
    const hit = lockedEl() === canvas ? pointAt() : null;
    if (hit) placer.turn(hit.x, hit.y, hit.z, (world.facing.get(hit.x + ',' + hit.y + ',' + hit.z) || 0) + d);
    return;
  }
  if (state.turning) { state.facing = (state.facing + d + WAYS) % WAYS; drawBars(); return; }
  if (e.shiftKey) state.bar = (state.bar + d + 9) % 9; else state.slot = (state.slot + d + 10) % 10;
  drawBars();
}, { passive: true });
canvas.addEventListener('mousedown', () => { if (wearing.shown()) wearing.open(null); else if (itemMenuShown()) itemMenuOpen(null); else if (!lockedEl() && !maker.on && !blueprinting.on) backToGame(); });
// Back to the game when a key or a button closes a window: the mouse is taken again in the same press, which counts as
// the person's own action. Where the browser says no (Esc just used, or the page not in front), a small Paused mark
// shows until a click brings it back.
const typing = () => { const a = document.activeElement; return !!a && (/^(INPUT|TEXTAREA|SELECT)$/.test(a.tagName) || a.isContentEditable); };
function backToGame() {
  document.getElementById('dim').hidden = true;
  // A test run takes the stand-in, never the real mouse.
  if (params.has('checks')) { if (!lock.held) { lock.held = canvas; document.dispatchEvent(new Event('pointerlockchange')); } return; }
  try {
    const asked = canvas.requestPointerLock();
    if (asked && asked.catch) asked.catch(() => showPaused());
  } catch (e) { showPaused(); }
}
function windowOpen() { return itemMenuShown() || wearing.shown() || rowMenuShown() || useCardShown() || !document.getElementById('blocks').hidden || !painterRoot.hidden || !quickRoot.hidden || maker.on || blueprinting.on; }
function showPaused() { document.getElementById('paused').hidden = !!lockedEl() || windowOpen() || params.has('still'); }
document.addEventListener('pointerlockchange', showPaused);
document.addEventListener('pointerlockerror', showPaused);
// The click-in guard: however the mouse was lost (Esc, Alt+Tab, another window), the click that brings it back only
// brings it back; nothing is placed, cleared, cut or cast until the next one.
let lockedAt = 0;
document.addEventListener('pointerlockchange', () => { if (lockedEl() === canvas) lockedAt = performance.now(); });
addEventListener('blur', showPaused);
// A check's sent moves carry their spot, not always a movement: the look is taken from the last spot, and a jump over
// half the view is the sender wrapping round inside it.
const lookFrom = { x: null, y: null, raw: null };
function moved(e) {
  if (!params.has('checks')) return [e.movementX, e.movementY];
  const was = lookFrom.x === null ? [e.clientX, e.clientY] : [lookFrom.x, lookFrom.y];
  lookFrom.x = e.clientX; lookFrom.y = e.clientY; lookFrom.raw = [e.movementX, e.movementY];
  let dx = e.clientX - was[0], dy = e.clientY - was[1];
  if (Math.abs(dx) > innerWidth / 2) dx -= Math.sign(dx) * innerWidth;
  if (Math.abs(dy) > innerHeight / 2) dy -= Math.sign(dy) * innerHeight;
  return [dx, dy];
}
window.lookFrom = lookFrom;
addEventListener('mousemove', e => {
  const [mx, my] = moved(e);
  if (lockedEl() !== canvas) return;
  player.yaw -= mx * 0.0025; player.pitch = Math.max(-1.5, Math.min(1.5, player.pitch - my * 0.0025));
});
addEventListener('mousedown', e => {
  if (lockedEl() !== canvas || performance.now() - lockedAt < 100) return;
  if (e.button === 1) e.preventDefault();
  act(e.button, e.shiftKey);
});
// A click: 0 left, 1 middle, 2 right, at what the crosshair points at; shift with Shift held.
function act(button, shift) {
  const e = { button };
  // The piece tools in the blueprint world take both clicks.
  if (pieceEdit.on && bpWorld.on && (button === 0 || button === 2)) { pieceClick(); return; }
  if (button === 1) {
    // The colour bits tool takes the colour pointed at; any other tool keeps its slot, so nothing is added to the bar.
    const inHand = heldId();
    if (inHand === TOOL) { const hit = pointAt(); const c = hit ? colourAt(hit) : null; if (c !== null) { quick.opts.picked(c); state.toolMat = colourAt.mat; } return; }
    if (inHand >= ITEM && itemOf(inHand).name === 'wand') { const near = pointAt(3), b = near && !world.bits.has(near.x + ',' + near.y + ',' + near.z) ? world.get(near.x, near.y, near.z) : AIR; if (b !== AIR && blocks.list[b].faces) placer.wandBlock(blocks.list[b].name); return; }
    if (inHand >= ITEM && itemOf(inHand).folder === 'Tools') return;
    const near = pointAt(3);
    if (!near) { state.slot = HAND; drawBars(); return; }
    placer.copy(near.x, near.y, near.z); return;
  }
  const inHand = heldId();
  // The rod: right click casts; any click while the line is in reels it.
  if (inHand >= ITEM && itemOf(inHand).name === 'rod' && fishing.on) { reel(); return; }
  // The Editor at a piece: its menu with Connected, its graph, or the connect card.
  if (button === 2 && editorInHand()) { editorClick(pieceLookedAt(), shift); return; }
  // Shift+right click with the rod: its tool menu, its bait.
  if (button === 2 && shift && inHand >= ITEM && itemOf(inHand).name === 'rod') { rowMenuOpen([['Bait: none', null]]); return; }
  // At a piece a right click takes back an item set on it or uses it, whatever is in hand; Shift+right click places
  // or uses what is held instead, as in other block games.
  if (button === 2 && !shift && rightUse()) return;
  // Shift+right click on her with an empty hand: a menu of one row opening her body and clothing.
  if (button === 2 && shift && inHand === EMPTY && herLooked()) { rowMenuOpen([['Change body and clothing', () => wearing.open('her')]]); return; }
  // The same on a creature that is tamed or neutral; an enemy one could wander off, so it is never opened.
  if (button === 2 && shift && inHand === EMPTY) { const cr = creatureLooked(); if (cr != null && lookable(cr)) { rowMenuOpen([['Change body and clothing', () => wearing.open(cr)]]); return; } }
  // Shift+right click with an empty hand at a piece opens its item menu; with the bits tool, the bits painter.
  if (button === 2 && shift && inHand === EMPTY && itemMenuOpen(pieceLookedAt())) return;
  if (button === 2 && shift && inHand === TOOL) { openBits(); return; }
  // The wand: left held clears, right held builds, over the rectangle of whole blocks dragged out on the face pressed.
  if (button === 2 && fillBlock() != null) { const hit = pointAt(); if (hit && hit.from) placer.fillWith(state.mode, hit.from[0], hit.from[1], hit.from[2], blocks.list[fillBlock()].name); return; }
  if (inHand >= ITEM && itemOf(inHand).name === 'wand') { const hit = pointAt(); if (hit && (button === 0 || button === 2)) bitDragStart(hit, button === 0, true); return; }
  // A left press at a creature nearer than the block pointed at hurts it, by what is in hand.
  if (button === 0 && inHand !== TOOL) { const cr = creatureLooked(); if (cr != null) { placer.hurt(cr, harmOf(heldName(inHand)), [player.pos.x, player.pos.y + 1, player.pos.z], 'player'); return; } }
  // A left press in Block mode starts wearing what it points at; what clears at once goes now.
  if (button === 0 && inHand !== TOOL) { holdBreak.on = true; const hit = pointAt(); if (hit) wearCell(hit.x, hit.y, hit.z, heldName(inHand), 0, 'you'); return; }
  // A food in hand: a right click eats it.
  if (inHand >= ITEM && itemOf(inHand).food) { if (button === 2) eatHeld(); return; }
  // The empty hand or a kitchen item: a right click uses a piece, gives a place zone the item, or takes one back.
  if (inHand === EMPTY || (inHand >= ITEM && itemOf(inHand).kitchen)) { if (button === 2) handUse(); return; }
  if (inHand >= ITEM && itemOf(inHand).name === 'rod') { if (button === 2) cast(); return; }
  const hit = pointAt(); if (!hit) return;
  const id = heldId();
  if (id >= ITEM && itemOf(id).bp) { if (e.button === 2) layBlueprint(itemOf(id).bp, blueprintSpot(itemOf(id).bp, hit), 'you'); return; }
  if (id >= ITEM) return;
  if (id !== TOOL) {
    if (e.button === 0) placer.clear(hit.x, hit.y, hit.z);
    else if (e.button === 2 && hit.from) {
      const [x, y, z] = hit.from;
      if (inPlayer(x, y, z, 1)) return;
      if (id <= -2) placer.fill(x, y, z, turnGrid(pieceOf(id).grid, state.facing));
      else {
        // A crystal or flowstone placed without a turn stands up from the face it was placed against.
        const f = state.facing || (blocks.list[id].footed ? footTurn([hit.x - x, hit.y - y, hit.z - z]) : 0);
        record([[x, y, z], [x, y - 1, z]], () => placer.place(x, y, z, blocks.list[id].name) && (!f || placer.turn(x, y, z, f)));
      }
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

// A menu of rows at the crosshair: a row picked runs, a click off it or Esc closes it.
const rowMenu = { el: null, picks: [] };
const rowMenuShown = () => !!rowMenu.el && !rowMenu.el.hidden;
function rowMenuOpen(rows) {
  if (!rowMenu.el) {
    const el = rowMenu.el = document.createElement('div'); el.id = 'rowmenu'; el.hidden = true; document.body.appendChild(el);
    el.addEventListener('click', e => { const b = e.target.closest('[data-row]'); if (!b) return; const f = rowMenu.picks[+b.dataset.row]; el.hidden = true; if (f) f(); if (!windowOpen()) backToGame(); });
    addEventListener('mousedown', e => { if (rowMenuShown() && !el.contains(e.target)) rowMenuOpen(null); }, true);
  }
  const was = rowMenuShown(); rowMenu.el.hidden = !rows;
  if (!rows) { rowMenu.picks = []; if (was && !windowOpen()) backToGame(); return false; }
  rowMenu.picks = rows.map(r => r[1]);
  rowMenu.el.innerHTML = rows.map((r, i) => '<button data-row="' + i + '">' + escHtml(r[0]) + '</button>').join('');
  Object.assign(rowMenu.el.style, { left: (innerWidth / 2 + 12) + 'px', top: (innerHeight / 2 + 20) + 'px' });
  if (lockedEl()) lockLet();
  return true;
}
// WEARING (the player's figure) and BODY AND CLOTHING (hers): what each wears slot by slot, put on from the bag.
const wornSlots = new Map(), wornSlotsOf = who => { const k = String(who); if (!wornSlots.has(k)) wornSlots.set(k, new Map()); return wornSlots.get(k); };
function tipsOn(r) {
  let tip = document.getElementById('imTip'); if (!tip) { tip = document.createElement('div'); tip.id = 'imTip'; tip.hidden = true; document.body.appendChild(tip); }
  r.addEventListener('mouseover', e => { const t = e.target.closest('[data-tip]'); tip.hidden = !t; if (!t) return; const b = t.getBoundingClientRect(); tip.textContent = t.dataset.tip; tip.style.left = (b.right + 4) + 'px'; tip.style.top = (b.bottom + 2) + 'px'; });
  r.addEventListener('mouseleave', () => { tip.hidden = true; });
}
const wearing = makeWearing({
  scene, canvas, placer, makeWindow, itemLook, storeSide, toast, slotsOf: wornSlotsOf, tips: tipsOn,
  wearer: who => wearerOf(who),
  figureAt(who) { return who === 'you' ? { at: player.pos.clone(), yaw: player.yaw } : who === 'her' && her.on ? { at: her.pos.clone(), yaw: her.yaw } : null; },
  bagTake(item) { const i = bag.findIndex(c => c.item === item); if (i < 0) return false; bag.splice(i, 1); return true; },
  bagGive(item) { bag.push({ item, by: 'you', at: Date.now() }); return true; },
  // A worn pack on the player is the bag's backpack, its slots its own.
  worn(who, item, on) { const n = WEARABLES[item] && WEARABLES[item].carries; if (who === 'you' && n) { state.backpack = on ? n : 0; itemMenuDraw(); } },
  // A creature in the window holds still until it shuts, as it stood before.
  shown(who) {
    const tip = document.getElementById('imTip'); if (tip) tip.hidden = true;
    const was = creatureList.get(lookStill.id); if (was) was.held = lookStill.held; lookStill.id = null;
    const c = typeof who === 'number' ? creatureList.get(who) : null; if (c) { lookStill.id = who; lookStill.held = c.held; c.held = true; }
  },
  // Shut over Blueprints or the Tab list, back to that window rather than the game.
  released: () => { if (!blueprinting.on && document.getElementById('blocks').hidden) backToGame(); },
  wornBits(who, item) { const w = wearerOf(who); return (w && wornBitsOwn.get(w.key + '|' + item)) || wearGrid(item); },
  wornBitsOwn(who, item) { const w = wearerOf(who), b = w && wornBitsOwn.get(w.key + '|' + item); return b ? Uint32Array.from(b) : null; },
  // Painted bits kept for this wearer (none goes back to the stock bits), each worn piece of it rebuilt.
  setWornBits(who, item, bits) {
    const w = wearerOf(who); if (!w || !WEARABLES[item]) return false;
    if (bits) wornBitsOwn.set(w.key + '|' + item, Uint32Array.from(bits)); else wornBitsOwn.delete(w.key + '|' + item);
    const grid = wornBitsOwn.get(w.key + '|' + item) || wearGrid(item);
    for (const k of wornKeys(w.body, item)) { const o = w.body.wornObject(k); if (o) { o.geometry.dispose(); o.geometry = bitGeometry(grid, -0.5, -0.5, -0.5, () => true); } }
    return true;
  },
  keepColours(who) { if (who === 'you') for (const k of Object.keys(PLAYER_COLOURS)) PLAYER_COLOURS[k] = playerBody.colour(k); },
  lookOf: who => lookOf(who), lookSet: (who, look) => lookSet(who, look), looksDays: () => looksDays(),
  looksRead: (key, then) => readFile('looks', key, then), looksWrite: (key, data) => writeFile('looks', key, data),
});
// Kept with the world: what the player and she wear by slot and each worn thing's own offset.
// A figure's looks as plain data (colours, leans, worn things' offsets and painted bits, grown parts) and set back from
// it (worn things' bits by the looks window): the steps of the looks history.
const LOOK_COLOURS = ['skin', 'hair', 'top', 'bottom', 'shoes'];
function lookOf(who) {
  const w = wearerOf(who); if (!w) return null; const b = w.body, pre = w.key + '|';
  return { colours: Object.fromEntries(LOOK_COLOURS.map(k => [k, b.colour(k)])), leans: b.leans(), own: b.wornList().map(x => [x.key, x.own]),
    bits: [...wornBitsOwn].filter(([k]) => k.startsWith(pre)).map(([k, v]) => [k.slice(pre.length), Array.from(v)]), parts: b.grown().map(n => [n, b.grown(n).saved()]) };
}
function lookSet(who, look) {
  const w = wearerOf(who); if (!w || !look) return false; const b = w.body, pre = w.key + '|';
  const good = {}; for (const k of LOOK_COLOURS) if (/^#[0-9a-f]{6}$/i.test((look.colours || {})[k] || '')) good[k] = look.colours[k]; b.tint(good);
  const leans = new Map(look.leans || []); for (const [n] of b.leans()) if (!leans.has(n)) b.lean(n, [0, 0, 0]); for (const [n, l] of leans) b.lean(n, l);
  const own = new Map(look.own || []); for (const x of b.wornList()) b.wearOffset(x.key, own.get(x.key) || null);
  const parts = new Map(look.parts || []); for (const n of b.grown()) if (!parts.has(n)) b.grow(n, false);
  for (const [n, list] of parts) if (b.parts.has(n)) { const g = b.grow(n, true); g.load(list); g.remesh(); }
  return true;
}
// How many days the looks history keeps a step, as Settings sets it.
const looksDays = () => { const n = Number(localStorage.getItem('placer.looksDays')); return n > 0 ? n : 7; };
function wearingSaved() {
  const slots = {}; for (const who of ['you', 'her']) if (wornSlotsOf(who).size) slots[who] = [...wornSlotsOf(who)];
  const colours = {}; for (const k of ['skin', 'hair', 'top', 'bottom', 'shoes']) colours[k] = playerBody.colour(k);
  // A part grown in bits keeps its chunks; a part never grown writes nothing.
  const parts = {}; for (const [who, b] of [['you', playerBody], ['her', herBody]]) { const n = b.grown(); if (n.length) parts[who] = n.map(name => [name, b.grown(name).saved()]); }
  return { slots, leans: { you: playerBody.leans(), her: herBody.leans() }, own: [...wornOwn].filter(([k]) => /^(you|her)\|/.test(k)), bits: [...wornBitsOwn].filter(([k]) => /^(you|her)\|/.test(k)).map(([k, b]) => [k, Array.from(b)]), colours, parts };
}
function wearingLoad(d) {
  if (wearing.shown()) wearing.open(null);
  for (const who of ['you', 'her']) {
    const m = wornSlotsOf(who);
    for (const item of m.values()) { placer.unwear(who, item); if (who === 'you' && WEARABLES[item] && WEARABLES[item].carries) state.backpack = 0; }
    m.clear();
  }
  for (const k of [...wornOwn.keys()]) if (/^(you|her)\|/.test(k)) wornOwn.delete(k);
  for (const k of [...wornBitsOwn.keys()]) if (/^(you|her)\|/.test(k)) wornBitsOwn.delete(k);
  for (const b of [playerBody, herBody]) { for (const [n] of b.leans()) b.lean(n, [0, 0, 0]); for (const n of b.grown()) b.grow(n, false); }
  if (!d || typeof d !== 'object') return;
  for (const [who, b] of [['you', playerBody], ['her', herBody]]) for (const [n, l] of Array.isArray(d.leans && d.leans[who]) ? d.leans[who] : []) if (typeof n === 'string' && Array.isArray(l)) b.lean(n, l);
  for (const [k, b] of Array.isArray(d.bits) ? d.bits : []) if (typeof k === 'string' && /^(you|her)\|/.test(k) && Array.isArray(b) && b.length === BITS * BITS * BITS) wornBitsOwn.set(k, Uint32Array.from(b));
  if (d.colours && typeof d.colours === 'object') { const good = {}; for (const k of ['skin', 'hair', 'top', 'bottom', 'shoes']) if (/^#[0-9a-f]{6}$/i.test(d.colours[k] || '')) good[k] = d.colours[k]; playerBody.tint(good); Object.assign(PLAYER_COLOURS, good); }
  for (const [k, o] of Array.isArray(d.own) ? d.own : []) if (typeof k === 'string' && /^(you|her)\|/.test(k) && o && Array.isArray(o.at) && Array.isArray(o.turn)) wornOwn.set(k, o);
  // Grown parts after the colours, so a colour set never touches their saved bits.
  for (const [who, b] of [['you', playerBody], ['her', herBody]]) for (const one of Array.isArray(d.parts && d.parts[who]) ? d.parts[who] : [])
    if (Array.isArray(one) && typeof one[0] === 'string' && b.parts.has(one[0]) && Array.isArray(one[1])) { const g = b.grow(one[0], true); g.load(one[1]); g.remesh(); }
  for (const who of ['you', 'her']) for (const [slot, item] of Array.isArray(d.slots && d.slots[who]) ? d.slots[who] : [])
    if (typeof slot === 'string' && WEARABLES[item] && placer.wear(who, item)) { wornSlotsOf(who).set(slot, item); if (who === 'you' && WEARABLES[item].carries) state.backpack = WEARABLES[item].carries; }
}
Object.assign(placer, {
  // The WEARING window on the player ('you') or her ('her'), null shuts it.
  wearing: who => wearing.open(who == null ? null : String(who)),
});
window.placerWearing = wearing;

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
    if (flight.on) fly(dt, took); else move(dt);
    if (ragShot.cam) { camera.position.copy(ragShot.cam[0]); camera.lookAt(ragShot.cam[1]); } holdTick(dt); wearTick(dt); spawnTick(dt); lootTick(dt); herTick(dt); simFrame(dt); maker.tick(dt); blueprinting.tick(); if (wearing.shown()) { playerFigure(); wearing.tick(); } saysTick(); entTagsTick(); keepChunks(); aim(); fishTick(now);
    if (climbing.film) filmClimb();
    if (now - mapAt > 500) { drawMap(); mapAt = now; }
    renderer.render(scene, camera); wearing.render();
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
  // Water and falls held still while the checks run, let go after with nothing left waiting.
  fall.hold = waterSim.hold = life.hold = true;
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
  // What grows follows the ground: across a few thousand columns, each plant only on its own ground, wet ones under
  // water with water over them, lilies on the shallows, pines at the cool foot of the snow, nothing on snow or ice.
  let misgrown = 0, swept = 0;
  for (let gx = -1500; gx < 1500; gx += 47) for (let gz = -1500; gz < 1500; gz += 47) {
    const col = world.column(gx, gz); swept++;
    const on = col.grows ? col.grows.block : null, wet = on === 'kelp' || /^coral_/.test(on || '');
    if (on && !(GROWS_ON[on] || []).includes(col.skin)) misgrown++;
    if (on && (wet ? col.top + col.grows.tall >= SEA : col.top < SEA)) misgrown++;
    if (col.lily && (SEA - col.top < 1 || SEA - col.top > 2)) misgrown++;
    if (col.tree && (col.skin !== 'dirt' || col.top >= SNOW - 3 || /pine/.test(col.tree.trunk) !== (col.top >= SNOW - 8))) misgrown++;
    if (col.dry && col.top >= SNOW - 3) misgrown++;
  }
  if (misgrown) wrong.push('plants on the wrong ground (' + misgrown + ' of ' + swept + ' columns)');
  // Rocks and gems lie in blobs in the stone, each at least 6 down at its middle, several kinds over a wide sweep.
  const rockKinds = new Set(); let rocksFound = 0, rocksWrong = 0, gemsFound = 0;
  for (let rx = -40; rx < 40; rx += 3) for (let rz = -40; rz < 40; rz += 3) for (let ry = -6; ry < 2; ry++) {
    const b = world.rockBlob(rx, ry, rz);
    if (!b) continue;
    rocksFound++; rockKinds.add(b.id); if (GEM_NAMES.includes(blocks.list[b.id].name)) gemsFound++;
    if (world.column(b.cx, b.cz).top - b.cy < 6 || world.rockAt(b.cx, b.cy, b.cz) !== b.id || !ROCK_NAMES.includes(blocks.list[b.id].name) && !GEM_NAMES.includes(blocks.list[b.id].name)) rocksWrong++;
  }
  if (rocksFound < 20 || gemsFound < 5 || rockKinds.size < 5 || rocksWrong) wrong.push('rocks: ' + rocksFound + ' blobs, ' + gemsFound + ' gems, ' + rockKinds.size + ' kinds, ' + rocksWrong + ' wrong');
  // Geodes round the start: some made, each in layers of its rock, its calcite and its gem round a hollow, none of them
  // stone for a name not found, and crystals by the budding stones.
  let geodesMade = 0, geodesWrong = 0, geodeCrystals = 0;
  const plainStone = blocks.byName.stone.id;
  for (let gx = -4; gx <= 4; gx++) for (let gz = -4; gz <= 4; gz++) for (let gy = -3; gy <= 0; gy++) {
    const g = world.geode(gx, gy, gz); if (!g) continue;
    geodesMade++;
    const ring = [world.get(g.cx + g.r, g.cy, g.cz), world.get(g.cx + g.r - 1, g.cy, g.cz), world.get(g.cx + g.r - 2, g.cy, g.cz)];
    if (ring[0] !== g.rock || ring[1] !== g.calcite || ring[2] !== g.gem && ring[2] !== g.other || g.r >= 4 && world.get(g.cx, g.cy, g.cz) !== AIR || [g.rock, g.calcite, g.gem].includes(plainStone)) geodesWrong++;
    if (g.crystal && g.r >= 6 && geodeCrystals < 50) for (let x = -g.r; x <= g.r; x++) for (let y = -g.r; y <= g.r; y++) for (let z = -g.r; z <= g.r; z++) if (world.get(g.cx + x, g.cy + y, g.cz + z) === g.crystal) geodeCrystals++;
  }
  if (geodesMade < 5 || geodesWrong || !geodeCrystals) wrong.push('geodes: ' + geodesMade + ' made, ' + geodesWrong + ' wrong, ' + geodeCrystals + ' crystals');
  // A plant turns with its facing: hung upside down (turn 12), the foot of its picture is at the top of its cell.
  const oneCrystal = f => ({ get: (x, y, z) => x || y || z ? AIR : blocks.byName.amethyst_crystal.id, facing: () => f, info: blocks.list, tile: tileOf, markers: false });
  const footAt = f => { const m = meshCells(oneCrystal(f), 0, 0, 0, CHUNK, true).cut; let top = -1; for (let k = 0; k < m.u.length / 2; k++) if (m.u[k * 2 + 1] === 0) top = Math.max(top, m.p[k * 3 + 1]); return top; };
  if (footAt(0) !== 0 || footAt(12) !== 1) wrong.push('a plant turning with its facing (' + footAt(0) + ', ' + footAt(12) + ')');
  // A crystal not turned stands up from what holds it: hung from stone above, on the floor once stone is under it too.
  const hangY = world.column(3, 3).top + 40, crystal = blocks.byName.amethyst_crystal.id, rock = blocks.byName.stone.id;
  world.set(3, hangY + 1, 3, rock); world.set(3, hangY, 3, crystal);
  const hanging = world.facingAt(3, hangY, 3, crystal); world.set(3, hangY - 1, 3, rock);
  const upright = world.facingAt(3, hangY, 3, crystal);
  for (const dy of [-1, 0, 1]) world.set(3, hangY + dy, 3, AIR);
  if (hanging !== 12 || upright !== 0 || footTurn([0, 1, 0]) !== 12 || footTurn([1, 0, 0]) !== 6) wrong.push('a crystal standing up from what holds it (' + hanging + ', ' + upright + ')');
  // Flowstones: in a made-up cave (calcite over 9 cells of air over calcite) each length hung and stood near its share,
  // sections from the tip; in the world a column hangs or stands whole from the end that rests on stone.
  const calc = blocks.byName.calcite.id, flowIds = world.flowOf(calc), cave = Object.create(world);
  cave.natural = (x, y) => (y >= 10 || y <= 0 ? calc : AIR); cave.flowNear = () => true;
  const hungN = [0, 0, 0, 0], stoodN = [0, 0, 0, 0]; let flowWrong = 0;
  for (let x = 0; x < 4000; x++) {
    const cells = []; for (let y = 1; y <= 9; y++) cells[y] = cave.flowstoneAt(x, y, 0, null);
    let h = 0; while (h < 4 && cells[9 - h] !== AIR) h++;
    let u = 0; while (u < 4 && cells[1 + u] !== AIR) u++;
    if (h) hungN[h - 1]++; if (u) stoodN[u - 1]++;
    for (let k = 1; k <= h; k++) if (cells[10 - k] !== flowIds[flowSection(h - k + 1, h) - 1]) flowWrong++;
    for (let k = 1; k <= u; k++) if (cells[k] !== flowIds[flowSection(u - k + 1, u) - 1]) flowWrong++;
    for (let y = 1 + u; y <= 9 - h; y++) if (cells[y] !== AIR) flowWrong++;
  }
  const offShare = n => n.some((c, i) => Math.abs(c - 4000 * FLOW_FILL[i]) > 4000 * FLOW_FILL[i] * 0.5);
  if (!flowIds || flowWrong || offShare(hungN) || offShare(stoodN)) wrong.push('flowstones in a cave (' + hungN + ' hung, ' + stoodN + ' stood, ' + flowWrong + ' wrong)');
  world.set(3, hangY + 1, 3, calc); for (let k = 0; k < 3; k++) world.set(3, hangY - k, 3, flowIds[3 - k]);
  const columnHung = [0, 1, 2].map(k => world.facingAt(3, hangY - k, 3, flowIds[3 - k]));
  world.set(3, hangY + 1, 3, AIR); world.set(3, hangY - 3, 3, calc);
  const columnStood = [0, 1, 2].map(k => world.facingAt(3, hangY - k, 3, flowIds[3 - k]));
  for (let k = -3; k <= 1; k++) world.set(3, hangY + k, 3, AIR);
  if (columnHung.join() !== '12,12,12' || columnStood.join() !== '0,0,0') wrong.push('a flowstone column turning whole (' + columnHung + ' / ' + columnStood + ')');
  // A cell holds a block past 255 whole.
  const wideCells = new World(world.seed, blocks); wideCells.set(0, 40, 0, 300);
  if (wideCells.get(0, 40, 0) !== 300) wrong.push('a block past 255 not kept in its cell');


  // Breaking: held, never a click; stages at their shares of the time; healing back to the stage only; a log whole;
  // grass to dirt halfway and grown back; hand and tool times; a blast; loot lying, gathering and taken.
  const picksWas = Object.assign({}, picks); Object.assign(picks, { loot: 'A', lands: 'B' });
  for (const w of breakChecks(120, y + 30, 120)) wrong.push('breaking: ' + w);
  for (const w of fellChecks()) wrong.push('felling: ' + w);
  // Grass that can spread: found from changes and new chunks only, nothing done in a still world, its step's cost.
  const grassed = grassChecks(World, blocks);
  for (const w of grassed.wrong) wrong.push('grass: ' + w);
  for (const w of partChecks()) wrong.push('parts: ' + w);
  for (const name of Object.keys(PART_ITEMS)) { const part = partOf(name); if (!part || !part.icon.startsWith('data:image/png')) wrong.push('parts: no picture for ' + name); }
  Object.assign(picks, picksWas); flashTick(10);
  const climbFrom = performance.now();
  try { for (const w of climbChecks()) wrong.push('climbing: ' + w); } catch (e) { wrong.push('climbing threw ' + e.message + ' at ' + String(e.stack || '').split('\n')[1]); climbScene('clear'); }
  if (performance.now() - climbFrom > 8000) wrong.push('climbing took ' + Math.round(performance.now() - climbFrom) + ' ms');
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
  // Each key pair, from each way and each look, walks four distinct turns home and steps back the other way.
  for (const yaw of [0, 0.3, Math.PI / 2, 2.5, Math.PI, -1.2]) for (const name of ['up', 'across', 'along']) for (let w = 0; w < WAYS; w++) {
    const a = keyAxis(name, yaw), seen = new Set([w]); let f = w;
    for (let i = 0; i < 4; i++) { f = turnAbout(f, a, 1); seen.add(f); }
    if (f !== w || seen.size !== 4 || turnAbout(turnAbout(w, a, 1), a, -1) !== w) { wrong.push('the ' + name + ' key pair does not walk four turns from way ' + w); break; }
  }
  const front = f => TURNS[f]([0, 0, 1]).map(n => Math.round(n) + 0).join();
  if (front(turnAbout(0, keyAxis('up', 0), 1)) !== '1,0,0') wrong.push('turning about up does not swing the front to the side');
  if (front(turnAbout(0, keyAxis('across', 0), 1)) === '0,0,1' || TURNS[turnAbout(0, keyAxis('along', 0), 1)]([0, 0, 1]).map(Math.round).join() !== '0,0,1') wrong.push('turning across or along the view moves the wrong faces');
  const logWay = world.facing.get(lx + ',' + ly + ',' + lz) || 0;
  placer.turn(lx, ly, lz, turnAbout(logWay, [0, 1, 0], 1), 'her');
  if ((world.facing.get(lx + ',' + ly + ',' + lz) || 0) !== turnAbout(logWay, [0, 1, 0], 1)) wrong.push('a placed block does not take a key pair turn');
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
  placer.mode('block');
  for (const w of creativeChecks()) wrong.push('creative: ' + w);
  if (placer.mode('bit') !== 'block' || document.querySelector('#mode [data-mode="bit"]')) wrong.push('no 1/16 mode left in the bar or by a call');
  state.folder = 'Tools'; openBlocks(true);
  const toolTiles = [...document.querySelectorAll('#blockGrid div span')].map(sp => sp.textContent), toolTile = toolTiles.includes('Colour bits tool');
  const kitchenTiles = Object.values(KITCHEN).every(k => toolTiles.includes(k.label)), folderNames = [...document.querySelectorAll('#folders div')].map(d => d.textContent);
  openBlocks(false); state.folder = 'All';
  if (!toolTile) wrong.push('the colour bits tool in Tools');
  if (!kitchenTiles || folderNames.includes('Kitchen')) wrong.push('pot, kettle and pan single items in Tools, no Kitchen folder');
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
    if (fishIn(placer.bag()) !== 1 || fishing.on) wrong.push('catch (' + steps + ' steps)');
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
    if (fishing.on || fishIn(placer.bag()) !== 1 || steps > 60) wrong.push('line snaps (' + steps + ' steps)');
    act(2); fishTick(fishing.until + 1); fishTick(fishing.until + 1);
    if (fishing.phase !== 'wait' || fishIn(placer.bag()) !== 1) wrong.push('got away');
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
  // The view moved by hand: the wheel brings the block in, Hand's left drag pans, the right drag turns.
  {
    const C = painter.cubeCanvas, r = C.getBoundingClientRect(), x = r.left + 12, y = r.top + 12, toolWas = painter.tool, zWas = painter.camera.position.z;
    const mouse = (type, b, dx) => (type === 'mousedown' ? C : window).dispatchEvent(new MouseEvent(type, { button: b, clientX: x + dx, clientY: y, bubbles: true, cancelable: true }));
    C.dispatchEvent(new WheelEvent('wheel', { deltaY: -100, clientX: x, clientY: y, bubbles: true, cancelable: true }));
    const nearer = painter.camera.position.z < zWas;
    painter.tool = 'hand'; mouse('mousedown', 0, 0); mouse('mousemove', 0, 60); mouse('mouseup', 0, 60);
    const panned = painter.cube.position.x > 0.05, turnWas = painter.cube.rotation.y;
    painter.tool = 'paint'; mouse('mousedown', 2, 0); mouse('mousemove', 2, 60); mouse('mouseup', 2, 60);
    const turned = Math.abs(painter.cube.rotation.y - turnWas) >= 0.3;
    painter.home(); painter.tool = toolWas; painter.turnTo('top');
    if (!nearer || !panned || !turned) wrong.push('the block editor: the wheel in ' + nearer + ', Hand panning ' + panned + ', the right drag turning ' + turned);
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
  // With Drag on, Edit's right click let go at once adds the one bit in front of the face pressed, as without Drag.
  painter.bits[bitAt(9, 15, 9)] = 0; const below = painter.bits[bitAt(9, 14, 9)];
  painter.endBox(painter.startBox({ bit: [9, 14, 9], out: [0, 1, 0] }, true));
  if (!painter.bits[bitAt(9, 15, 9)] || painter.bits[bitAt(9, 14, 9)] !== below) wrong.push('a right click with Drag adding the bit in front');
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
  // The side column scrolls down only, nothing in it wider than it, the colour square its own size.
  const pside = painterRoot.querySelector('.pside'), svSize = painter.sv.getBoundingClientRect();
  if (getComputedStyle(pside).overflowX !== 'hidden' || pside.scrollWidth > pside.clientWidth || Math.round(svSize.width) !== painter.sv.width + 2) wrong.push('the block editor side column scrolling down only (' + pside.scrollWidth + ' in ' + pside.clientWidth + ', square ' + Math.round(svSize.width) + ')');
  // The Looks drawer: the stone's looks from every pack; its header folds it shut and open, kept; a look laid on the side
  // in view only, then on all six.
  const stoneLooks = looks.list(Object.values(blocks.byName.stone.faceFiles || {})).length;
  if (stoneLooks < 80) wrong.push('the Looks drawer listing the stone looks (' + stoneLooks + ')');
  const openWas = looks.open, lbody = looks.el.querySelector('.lbody');
  looks.fold(false);
  const shutRight = lbody.offsetHeight === 0 && looks.el.classList.contains('shut') && localStorage.getItem('placer.looksOpen') === '0';
  // The triangle as drawn: its coloured border's point through its turn, at the Looks label folded and down open.
  const tri = looks.el.querySelector('.tri'), lookLabel = looks.el.querySelector('.lhead span');
  const apex = () => {
    tri.style.transition = 'none';
    const cs = getComputedStyle(tri), m = new DOMMatrix(cs.transform === 'none' ? undefined : cs.transform);
    const side = ['Top', 'Right', 'Bottom', 'Left'].find(k => parseFloat(cs['border' + k + 'Width']) > 0 && !/rgba\(0, 0, 0, 0\)|transparent/.test(cs['border' + k + 'Color']));
    const v = { Top: [0, 1], Bottom: [0, -1], Left: [1, 0], Right: [-1, 0] }[side] || [0, 0];
    tri.style.transition = '';
    return [Math.round(m.a * v[0] + m.c * v[1]), Math.round(m.b * v[0] + m.d * v[1])];
  };
  const shutApex = apex(), tr = tri.getBoundingClientRect(), lr = lookLabel.getBoundingClientRect();
  const atLabel = shutApex[1] === 0 && shutApex[0] * ((lr.left + lr.right) / 2 - (tr.left + tr.right) / 2) > 0;
  looks.fold(true);
  const openApex = apex();
  if (!atLabel || openApex.join() !== '0,1') wrong.push('the Looks triangle pointing at Looks folded and down open (' + shutApex + ' / ' + openApex + ')');
  if (!shutRight || lbody.offsetHeight === 0 || localStorage.getItem('placer.looksOpen') !== '1') wrong.push('the Looks drawer folding by its header');
  looks.fold(openWas);
  painter.load({ name: 'selftest_edit', label: 'selftest_edit', pixels: sides }); painter.turnTo('front');
  const looked = zz => { let n = 0; for (let by = 0; by < BITS; by++) for (let bx = 0; bx < BITS; bx++) if ((painter.bits[bitAt(bx, by, zz)] & 0xffffff) === 0x112233) n++; return n; };
  painter.layFace([painter.facing()], Array(256).fill(0x112233));
  if (painter.facing() !== 'front' || looked(BITS - 1) !== 256 || looked(0) !== 0) wrong.push('a look laid on the side in view (' + looked(BITS - 1) + ', ' + looked(0) + ')');
  painter.layFace(['right', 'left', 'top', 'under', 'front', 'back'], Array(256).fill(0x112233));
  if (looked(0) !== 256) wrong.push('a look laid on all six sides');
  painterRoot.hidden = true; ['blocks', 'dim'].forEach((k, i) => { document.getElementById(k).hidden = shown[i]; });
  // Every scrollbar in the one grey: each list that scrolls takes the shared rule's thumb and track, and the timeline
  // draws its own bar in the same two.
  const barSheet = getComputedStyle(document.documentElement), barWant = ['--scroll-thumb', '--scroll-track'].map(v => barSheet.getPropertyValue(v).trim());
  const asRgb = c => { const p = document.createElement('i'); p.style.color = c; document.body.appendChild(p); const v = getComputedStyle(p).color; p.remove(); return v; };
  const barRgb = barWant.map(asRgb).join(' ');
  const offBars = [...document.querySelectorAll('*')].filter(el => { const cs = getComputedStyle(el); return /auto|scroll/.test(cs.overflowY + cs.overflowX) && cs.scrollbarColor !== barRgb; });
  const drawnBar = maker.bar();
  if (barWant.join() !== '#5a5650,#242220' || offBars.length || drawnBar[1] !== barWant[0] || drawnBar[0] !== barWant[1]) wrong.push('the scrollbars in one grey (' + offBars.length + ' off, ' + offBars.slice(0, 3).map(el => el.id || el.className).join(', ') + '; drawn ' + drawnBar.join(' ') + ')');
  // Every window: Esc closes the one open (the editor back to Tab's, then Tab's), and its title bar moves it.
  const esc = () => dispatchEvent(new KeyboardEvent('keydown', { code: 'Escape', key: 'Escape' }));
  const tabWin = document.getElementById('blocks');
  openBlocks(true); esc();
  if (!tabWin.hidden) wrong.push('Esc closing the Tab window');
  // E over the Tab list: the character screen, Esc back to the list; its search field keeps the key.
  openBlocks(true); document.activeElement.blur && document.activeElement.blur();
  dispatchEvent(new KeyboardEvent('keydown', { code: 'KeyE', key: 'e' }));
  const overTab = wearing.shown() && !tabWin.hidden;
  const wearX = document.querySelector('#wearw .wt button.x'), wearEdit = document.querySelector('#wearw .wt [data-a="edit"]');
  if (!wearX || !wearEdit || wearX.offsetHeight !== wearEdit.offsetHeight) wrong.push('the WEARING bar X a button like Edit');
  esc();
  const backTab = !wearing.shown() && !tabWin.hidden && !lockedEl();
  document.getElementById('search').focus(); dispatchEvent(new KeyboardEvent('keydown', { code: 'KeyE', key: 'e' }));
  const tabTyped = wearing.shown(); if (tabTyped) wearing.open(null);
  document.getElementById('search').blur(); esc();
  if (!overTab || !backTab || tabTyped || !tabWin.hidden) wrong.push('E opening the character screen over the Tab list (' + overTab + ', ' + backTab + ', ' + tabTyped + ')');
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
  // The keys by what they do: E the character screen in play, I nothing; Inventory bound to I the other way about; a
  // move by its bound key; Shift+right click with the bits tool the painter, with the rod its menu.
  const keyDown = code => dispatchEvent(new KeyboardEvent('keydown', { code, key: code })), keyUp = code => dispatchEvent(new KeyboardEvent('keyup', { code, key: code }));
  const tap = code => { keyDown(code); keyUp(code); };
  tap('KeyI'); const iNothing = !wearing.shown(); tap('KeyE'); const eOpens = wearing.shown(); tap('KeyE'); const eShuts = !wearing.shown();
  binds.inventory = 'KeyI'; tap('KeyE'); const eFree = !wearing.shown(); tap('KeyI'); const iBound = wearing.shown(); tap('KeyI'); binds.inventory = KEY_DEFAULTS.inventory;
  binds.forward = 'ArrowUp'; keys.add('ArrowUp'); const moved = heldMoves().has('KeyW') && !heldMoves().has('ArrowUp'); keys.delete('ArrowUp'); binds.forward = KEY_DEFAULTS.forward;
  const keySlotWas = state.slot, inSlot = bars[state.bar][state.slot === HAND ? state.last || 0 : state.slot]; setHeld(TOOL); act(2, true);
  const bitsShown = !painterRoot.hidden || !quickRoot.hidden; esc(); if (!quickRoot.hidden) esc();
  setHeld(ITEM + items.findIndex(i => i.name === 'rod')); act(2, true); const rodMenu = rowMenuShown() && rowMenu.el.textContent === 'Bait: none'; rowMenuOpen(null);
  setHeld(inSlot); state.slot = keySlotWas; drawBars();
  if (!iNothing || !eOpens || !eShuts || !eFree || !iBound || !moved || !bitsShown || !rodMenu || wearing.shown()) wrong.push('the keys by what they do: ' + [iNothing, eOpens, eShuts, eFree, iBound, moved, bitsShown, rodMenu].join(' '));
  // Settings: a Keybinds row waits for a key and takes it, the one that had it taking the old key; Esc changes nothing;
  // Reset puts back every default; Looks keeps a whole number of days; Creatures only in creative, a click sets one down.
  {
    const keysWas = JSON.stringify(binds), creativeWas = localStorage.getItem('placer.creative'), daysWas = localStorage.getItem('placer.looksDays');
    const press = code => dispatchEvent(new KeyboardEvent('keydown', { code, key: code }));
    state.tab = 'settings'; settingsAt.view = 'Keybinds'; settingsAt.wait = null; openBlocks(true);
    const row = what => document.querySelector('#setMain [data-bind="' + what + '"]');
    const shown = !document.getElementById('keysBody').hidden && document.getElementById('blockBody').hidden && document.querySelectorAll('#setMain .list.keys').length === 5 && !!document.querySelector('#setMain [data-reset]');
    row('forward').click(); const waits = row('forward').textContent === 'Press a key' && row('forward').classList.contains('gold');
    press('KeyS');
    const took = binds.forward === 'KeyS' && binds.back === 'KeyW' && JSON.parse(localStorage.getItem('placer.keys') || '{}').forward === 'KeyS' && row('forward').textContent === 'S' && !settingsAt.wait;
    row('jump').click(); press('Escape'); const escaped = binds.jump === 'Space' && !settingsAt.wait && !document.getElementById('blocks').hidden;
    document.querySelector('#setMain [data-reset]').click(); const reset = JSON.stringify(binds) === JSON.stringify(KEY_DEFAULTS) && localStorage.getItem('placer.keys') === null;
    settingsAt.view = 'Skins history'; drawSettings(); const box = document.getElementById('looksDays');
    box.value = '3'; box.onchange(); const daysSet = looksDays() === 3 && localStorage.getItem('placer.looksDays') === '3';
    box.value = '0'; box.onchange(); const daysKept = looksDays() === 3 && box.value === '3';
    if (daysWas === null) localStorage.removeItem('placer.looksDays'); else localStorage.setItem('placer.looksDays', daysWas);
    localStorage.setItem('placer.creative', '0'); state.tab = 'all'; state.folder = 'Creatures'; openBlocks(true);
    const hiddenOff = state.folder === 'All' && ![...document.querySelectorAll('#folders div')].some(d => d.textContent === 'Creatures');
    localStorage.setItem('placer.creative', '1'); state.folder = 'Creatures'; openBlocks(true);
    const tiles = [...document.querySelectorAll('#blockGrid [data-creature]')], pictured = tiles.length === Object.keys(CREATURES).length && tiles.every(t => /^url\("?data:image\/png/.test(t.style.backgroundImage));
    const had = new Set(creatureList.keys()); if (tiles[0]) tiles[0].click();
    const added = [...creatureList.keys()].filter(id => !had.has(id)), setDown = added.length === 1 && document.getElementById('blocks').hidden;
    for (const id of added) placer.creatureGone(id);
    if (creativeWas === null) localStorage.removeItem('placer.creative'); else localStorage.setItem('placer.creative', creativeWas);
    Object.assign(binds, JSON.parse(keysWas)); keysSave(); settingsAt.view = 'Keybinds'; state.tab = 'all'; state.folder = 'All'; openBlocks(false);
    if (!shown || !waits || !took || !escaped || !reset || !daysSet || !daysKept || !hiddenOff || !pictured || !setDown) wrong.push('the Settings tab and the Creatures folder: ' + [shown, waits, took, escaped, reset, daysSet, daysKept, hiddenOff, pictured, setDown].join(' '));
  }
  // Shift+right click with the colour bits tool: the full editor on the block pointed at in the tool's colour, a colour
  // picked there the tool's, Minimal view to the small picker and back; the Tab window's editor without the box.
  const bitsToolWas = state.tool, minWas = state.minimal, bitsRecentWas = (colours.recent || []).slice(); state.minimal = false; state.tool = 0x2266aa;
  openBits({ x: kx, y: ky, z: kz }); const mbox = painterRoot.querySelector('[data-minimal]');
  const fullOpen = !painterRoot.hidden && painterRoot.querySelector('[data-save]').textContent === 'Save in place' && painterRoot.querySelector('[data-savenew]').style.display !== 'none' && !!mbox && mbox.closest('label').style.display !== 'none' && !mbox.checked && painter.colour === 0x2266aa;
  painter.setColour(0x123456); const synced = state.tool === 0x123456;
  if (mbox) { mbox.checked = true; mbox.dispatchEvent(new Event('change')); }
  const toSmall = painterRoot.hidden && !quickRoot.hidden && state.minimal;
  const qbox = quickRoot.querySelector('[data-flag="minimal"]'), qTicked = !!qbox && qbox.checked; if (qbox) { qbox.checked = false; qbox.dispatchEvent(new Event('change')); }
  const toFull = quickRoot.hidden && !painterRoot.hidden && !state.minimal; esc();
  openPainter(null); const tabNoBox = !!mbox && mbox.closest('label').style.display === 'none' && painterRoot.querySelector('[data-savenew]').style.display === 'none'; esc();
  state.tool = bitsToolWas; state.minimal = minWas; colours.recent = bitsRecentWas;
  try { localStorage.setItem('placer.tool', String(bitsToolWas)); localStorage.setItem('placer.minimal', minWas ? '1' : '0'); localStorage.setItem('placer.colours', JSON.stringify(colours)); } catch (e) {}
  if (!fullOpen || !synced || !toSmall || !qTicked || !toFull || !tabNoBox || !painterRoot.hidden || !quickRoot.hidden) wrong.push('E with the bits tool: ' + [fullOpen, synced, toSmall, qTicked, toFull, tabNoBox]);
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
  for (const w of groundChecks()) wrong.push('feet on the ground: ' + w);
  for (const w of jointKindChecks()) wrong.push('joint kinds: ' + w);
  for (const w of jointClampChecks()) wrong.push('joint clamps: ' + w);
  for (const w of ragdollChecks()) wrong.push('ragdolls: ' + w);
  // A throw in the maker's checks named with where it was, the maker closed so the checks after it still run.
  try { for (const w of makerChecks()) wrong.push('animation maker: ' + w); } catch (e) { wrong.push('animation maker threw: ' + (e && e.message) + ' at ' + String((e && e.stack) || '').split(String.fromCharCode(10)).slice(1, 3).join(' ')); try { maker.close(); leaveBlueprint(); } catch (x) {} }
  for (const w of graphChecks()) wrong.push('blueprinting: ' + w);
  // An old Play animation's limbs left out, turned on load into the parts it plays on, leave out the same joints, with
  // the load not counted as a change; a piece's old list dropped.
  for (const kind of ['fox', 'cerbear', 'trex']) {
    if (!jointsOfKind.has(kind)) jointsOfKind.set(kind, [...makeFigure(kind).body.joints.keys()]);
    const joints = jointsOfKind.get(kind), old = ['Head', 'Left arm'], was = joints.filter(n => old.some(l => limbPattern[l].test(n)));
    const g = { kind, vars: [], pages: [{ nodes: [{ id: 2, type: 'play', set: { clip: 'walk', limbs: old.slice() } }], wires: [] }] }, changed = upgradeGraph(g), s = g.pages[0].nodes[0].set;
    if (changed || s.limbs || partsOffOf(joints, s.parts || []).sort().join() !== was.sort().join()) wrong.push('an old Play animation playing the same on its parts: ' + kind);
  }
  const pg = { kind: 'piece_oven', vars: [], pages: [{ nodes: [{ id: 2, type: 'play', set: { clip: 'open', limbs: ['Head'] } }], wires: [] }] }; upgradeGraph(pg);
  const og = { kind: 'bear', vars: [], pages: [{ nodes: [{ id: 2, type: 'nearby', set: { range: 10, kind: 'bear' } }], wires: [] }] };
  if (!upgradeGraph(og) || og.kind !== 'cerbear' || og.pages[0].nodes[0].set.kind !== 'cerbear') wrong.push('an old bear blueprint not read as the cerbear');
  if (pg.pages[0].nodes[0].set.limbs || pg.pages[0].nodes[0].set.parts) wrong.push('an old Play animation on a piece playing it whole');
  for (const w of blueprintingChecks()) wrong.push('blueprinting: ' + w);
  for (const w of chunkChecks()) wrong.push('pieces: ' + w);
  for (const w of farBuildChecks()) wrong.push('far builds: ' + w);
  for (const w of viewChecks()) wrong.push('views: ' + w);
  for (const w of simChecks()) wrong.push('world step: ' + w);
  for (const w of piecesChecks()) wrong.push('jointed pieces: ' + w);
  for (const w of wearChecks()) wrong.push('worn things: ' + w);
  for (const w of bitMaterialChecks()) wrong.push('bit materials: ' + w);
  for (const w of wearingWindowChecks()) wrong.push('the WEARING window: ' + w);
  for (const w of statesChecks()) wrong.push('named states: ' + w);
  for (const w of consoleChecks()) wrong.push('press zones: ' + w);
  for (const w of editorChecks()) wrong.push('the Editor: ' + w);
  for (const w of spawnChecks()) wrong.push('creature spawning: ' + w);
  try { const t0 = performance.now(); for (const w of fallChecks()) wrong.push('falling and flowing: ' + w); fall.ms = Math.round(performance.now() - t0); } catch (e) { fall.quiet = false; wrong.push('falling and flowing threw: ' + e.message); }
  try { for (const w of lifeChecks()) wrong.push('survival: ' + w); } catch (e) { life.force = false; wrong.push('survival threw: ' + e.message); }
  fall.queue.length = 0; waterSim.due.clear(); fall.hold = waterSim.hold = life.hold = false;
  physics.on = !params.has('still');
  // Standing keeps the turn and look asked; dry ground found apart from it.
  const stoodFrom = placer.where();
  placer.stand(stoodFrom.x, stoodFrom.z, 90, -20);
  const stood = placer.where();
  if (Math.abs(stood.turn - 90) > 0.01 || Math.abs(stood.look + 20) > 0.01) wrong.push('standing dropped its turn or look (' + stood.turn.toFixed(1) + ', ' + stood.look.toFixed(1) + ')');
  if (typeof placer.standDry !== 'function' || placer.stand.length !== 4) wrong.push('two stands under one name');
  placer.stand(stoodFrom.x, stoodFrom.z, stoodFrom.turn, stoodFrom.look);
  // Every face has a tile of its own in the atlas, none laid past its last; a block saved over keeps its tiles.
  const tiles = atlasUse(), most = Math.max(...Object.values(slot)) + 1;
  if (tiles.used > tiles.size || most > tiles.size) wrong.push('the atlas overfull, ' + Math.max(tiles.used, most) + ' faces for ' + tiles.size + ' tiles');
  const relaid = blocks.list.filter(b => b.pixels).pop();
  if (relaid) { lay(relaid); if (atlasUse().used !== tiles.used) wrong.push('a block saved over took new atlas tiles'); }
  // What a pass covers, one check's words a line, joined as they always were: a new check adds its own line, so
  // two branches adding checks meet on separate lines rather than in one.
  const passed = [
    'place',
    'grass to dirt',
    'bit',
    'Q through Block',
    'Flat fill and Fill down with no 1/16 mode',
    'paint',
    'save and load',
    '1/16 cut and build',
    'point at a bit',
    'copy',
    'turn',
    'swim in',
    'up and out',
    'three bits in a row and walking on',
    'fishing',
    'the fight (hooked, no walking, landed, the float on water, red kept on a turn, the line snapping)',
    'undo and redo',
    'clear a cut block',
    'turn a cell of bits',
    'copy a chiseled block',
    'place it',
    'clear it',
    'bring it back',
    'the click-in guard',
    'Tab in and out',
    'plants on their own ground',
    'rocks and gems in blobs in the stone',
    'geodes in layers round a hollow, crystals by their budding stones',
    'plants turning with their facing',
    'crystals and flowstones standing up from what holds them',
    'flowstones hung and stood in caves at their shares, sections from the tip, a column turning whole',
    'a block past 255 kept in its cell',
    'no see-through picture drawn solid',
    'one oven front',
    'a map saved and loaded',
    'a version 2 save',
    'the blueprint floor',
    'a blueprint built',
    'saved',
    'left',
    'placed turned and undone',
    'its ghost in hand',
    'tools in one hit and the rest in three',
    'digging 100 down',
    'all 24 ways a block can lie',
    'the minimap 1',
    '000 down',
    'the empty hand',
    'level markers only while held',
    'water only with water in hand',
    'flat fill and fill down',
    'Q through four',
    'the colour bits tool in Tools',
    'pot',
    'kettle and pan in Tools with no Kitchen folder',
    'plant ghosts as their two crossed pictures',
    'middle click taking a colour with the bits tool and nothing with the rod',
    'her area fill and clear in one undo step',
    'F editing the block pointed at in place and undone in one step',
    'E with the colour bits tool opening the full block editor on the block pointed at in its colour with Save in place and Save to My blocks, a colour picked there the tool colour, Minimal view swapping to the small picker and back',
    'the wand taking the block pointed at',
    'a floor dragged with it and undone in one step',
    'a click with it clearing one',
    'the block editor fill',
    'size slider',
    'taking away and adding',
    'and its block placed as bits',
    'every scrollbar in the one grey',
    'Esc closing each window',
    'a window moved by its title bar and resized by its corner grip',
    'the editor drag on the layer pressed',
    'an editor drag let go before the hold one bit',
    'middle click in the editor taking a colour',
    'colour changes in the history',
    'a drag let go before the hold one bit',
    'her walk',
    'turn',
    'step aside',
    'jump',
    'crouch at an edge',
    'place and break',
    'her body of ten joints inside their limits',
    'standing on its feet',
    'stepping as she walks and settling when she stops',
    'crouching and up again',
    'her colours by part',
    'her step held at its widest',
    'her skeleton shown and hidden',
    'her picture in place of her body turned to the camera',
    'her picture from a data URL only',
    'her walk to a point and her blueprint built beside the player block by block',
    'the colour bits tool Drag (a rectangle built and undone in one step, a press taking one bit)',
    'her bitArea',
    'the plane grid',
    'creatures (spider, chicken, fox, ferret) walking with stance feet held and knees inside their limits',
    'carried by their anchors',
    'wading the shallow and round the deep',
    'clips on layers (walk on 0 and aim on 1, aim with the left arm off following walk, prepare sword swapped onto 1 with walk going on)',
    'look-at inside the neck limits',
    'joint overrides (a limp arm swinging more walking and settling after, inside its limits, look-at on 2 over head keys on 1, halfway at 0.5, under them on 0, a fade, Hidden and back, set through the calls)',
    'the animation maker (rings on the joint O, ring axes on the part axes after three turns, keyed, held in limits, each joint O and one outer ball, a keyed joint driven alone, the anchor rings, the dock with its Layers tab, a folded limb group, the frames field, Frame and Snap, Blank, Copy, Paste and Mirror, a clip mirrored, a mark, a preset on a row and one kept, a joint previewed Limp, Weighted, Hidden and Keyed, the Overrides tab, a pose saved, renamed and keyed, a joint chip on a layer, Then, Play ticked, From frame 1, Walk with her)',
    'Blueprinting (a guard heard a noise, set its flags, walked to the spot, looked around through a function and went back to Patrol on its flag, a lower state refused, a state timer, a function output, for each, pick nearest, stepping one node at a time, a backup call reaching an ally in range and not one out of it, a Branch Selection sending a pressed zone out its matching option or Else, Damaged going down a Branch on its lock broken, an old Lock broken graph turned over, an endless loop stopped and logged, a 33rd run dropped; capture: 12 foxes with 2 picked logging alone, the last 5 minutes kept after 6, nothing with capture off, an 11th pick letting go of the oldest with its warning, kind_number and kind_Name names, Clear keeping the picks, a row let go, Remove all leaving 0 of 10, picked foxes glowing and let go not; boxes with INPUT and SETTINGS, plain wires each from its pin to its pin and none under a box, the Nodes tab folding every node by group with counts, a search, a pin tip and a node dragged onto the graph, the right-click menu folding the same way, the capture log below SETTINGS folded and opened by its LOG bar, Esc closing it)',
    'jointed pieces (the oven as a body with its door on an O * joint, the door swung open a quarter turn and its zone with it, the stove top spot, a pose snapped to quarters, kitchen items of bits; set down as plain blocks with one record, Interact opening its door on its graph with the door lifted while it swings and laid flat after, shutting it, the door swung over a block leaving it be and standing apart, saved and loaded so and shut back, a Collider clip refused, a pot set on the stove top from the hand firing Item placed, taken back into the hand and set again, a taken spot refused, a block in hand taking the pot into the bag and opening the oven by a right click and placed on the pot by Shift+right click, the item menu (opened by Shift+right click with an empty hand on Stove top, Inside and Door with the Use zone of the door hidden, fish from the bag put inside and taken back, a taken slot refused, All blocks hidden outside Creative and searched in it, a fish stack moved in and out by Shift+click and dropped outside the window to lie ahead a moment, 70 stone and 20 pots as stacks of 64 and 6 and 16 and 4, storage in the bag tab as Body (pockets and a jacket of 4 slots in one count) and Packs (an 18 slot backpack, a potion bag and a toolbelt in one count, the toolbelt taking a pot first), nothing in it not exposed, the Branch exposed as one toggle reading Open while shut and Close while open, both clips exposed as their own buttons, the door Min and Max exposed and typed in, slots put, read and taken out to lie at the slot by the graph nodes, a slot kind read, a hidden slot of one stack taking two fish and refusing cooked fish with what is taken laid, an old Hidden Place zone made a slot), a creature using it, a pot on the door riding it open and back, saved and loaded, broken whole and undone as plain blocks, her body seated on the sit zone of a bench and up again, actions by animation name (a lie zone named Lay, Sleep seating her with one of her sleep or lay clips at random, picked, forced, her own when the bones do not fit; Sit on, Act on and Get up; the Use card naming the bed, lay a plain row and sleep a folder of random and its clips, each pick seating her so; the clip Name box tip), its joints and zones kept through the blueprint world with the tools drawing its O * and zones, a Use zone named and marked Shown or Hidden, a Place zone set to cook and always shown, a hidden slot made, sized, set to take food and cook and removed in the Slots tab, a clamp on the oven door alone holding Set joint angle, the Joint panel making a hinge on Y with a stretch, a top speed and its Max exposed kept in the blueprint, a Collider swing stopping at a block and pushing a fox aside, a lock on the stone oven door held, broken and mended with hits swinging the door, lock toughness by material (planks 1, stone 2, glass 0.6, sand 0.5), a fox neck hit, locked, broken and mended), worn things on attachment points (a backpack on her back riding her spine as it turns, boots on both feet, a hat and a ribbon, a fox pack and a ribbon on a fox), the fit holding her in a T pose and lying, an offset moving the pack kept for the next time and reset, the WEARING window (the player figure with eleven slots and six Extras beside BAG and no fit row, a pack refused on Head, the backpack put on Back from the bag carrying 18 and the hat on Head, the drawn view, Edit opening the block editor on the player in a T pose with the bag picked, its handles, Attach and size, Reset undoing a move, a pose held, a move and painted bits kept by Confirm back in the world, Model editor picking the upper torso and painting it, Close putting it back, saved and loaded with the move and paint, taken off into the bag, the one row menu opening BODY AND CLOTHING on her with the hat on her Head)',
    'joint kinds (a hinge on its one axis, a slide that only slides, a ball stretching along its bone inside its range, one body clamped and let go, a Set override turning and stretching, a top speed holding a snap)',
    'joint clamps (one fox, all of its kind and one made after, its own let go back to its kind, the kind kept with the world)',
    'ragdolls (a fox killed on a deck tumbling off it and lying dead, a spider knocked into a wall kept out of it and getting up to walk on, one by the call let go, a small harm only hurting, no point deep in a block)',
    'feet on the ground (fox, ferret, chicken, spider, crab, cerbear, crystal rex and tyrannosaur walking and through every clip frame by frame, none under the ground)',
    'true and false (the type and the ways out of a Branch by those names, an old yes / no graph turned over on load with its wires kept)',
    'the Editor (its icon, a right click with it opening the menu with Connected and an empty hand or a pot without, the held copy saved with its flags kept and unsaved edits dropped, an i dot in the held graph kept on Save and dropped without, connecting with Cancel and x, Send message to the network by kind and type and to the chat and console, plain refIDs and two line names, a controller opening two ovens, names, refIDs, links and graphs kept)',
    'Branch Conditions (each option its own If, And or Or, the first that holds going out, none out Else)',
    'lengths in mc and c (16mc to 1c, typed with either or bare in the field unit, the sink, a zone reach, a joint stretch and the Blueprinting ranges)',
    'hit chances (the empty hand 1, a knock, stagger or flinch by one roll likelier the bigger the hit, a stagger pushing back)',
    'named states (curtains to Half and Open standing apart and Closed laid back as blocks, a door set to 40 percent by the graph of its panel naming it and to 100 laid flat, the small door in a gate leaf opening alone and riding the leaf as the gate opens, a post asking on the Use card, a name on it played, a click off it closing it, a state saved on the States tab)',
    'press zones (a console of six buttons pressed by a right click setting the curtains Open, Half and Closed, the door to 40 and shut and the gate open and shut through its graph of one Pressed into one Branch Selection, a 2mc cap sinking two layers as one part and springing back, a light only cap lit while pressed, the gate toggle staying in and lit until pressed again with on and off on its Pressed event, the oven door opened and shut by a right click on its Press zone)',
    'falling and flowing (a water source spreading 7 cells with levels 1 to 7 and none past, drained when the source goes, held in a trench, falling off a ledge then spreading, sand placed in the air settling, a block placed floating staying, a beam cut from its pillar staying where it is)',
    'survival (Left Ctrl keeping the player on a ledge and the eyes lower, a fall of 8 taking 5 and one of 3 none, breath lasting 10 seconds under water then 1 a second, lava 2 each half second, healing while fed, hunger draining faster running, starving never below 1, back at the world spawn at 0 with the bag kept, the same food giving less soon after and full again later, a fourth kind giving one more, eating from the hand with the next from the bag, health, breath, food and the diet saved with the world and loaded back)',
    'Play animation parts (an old list of limbs left out playing the same as the parts it became, a piece playing whole)',
    'standing keeping its turn and look',
    'creature spawning (big sites 900 apart and bosses 2700, every kind on its own ground or at its den, the day reroll and the 10 to 40 minute refill off one due list, standing and moving ranges, fish by their water and the zone running out and back, creatures made near and put away far with their record, a den built from the world\'s blocks and not counted as built, kept with the world)',
    'bit materials (a stone cut into keeping stone in its bits, a bit placed from a block keeping its block, painted keeping its material, material 200 kept whole and mapped back from a file list, a file list mapped to this session with an unknown name and old bits left matter, a blueprint read back the same way, the 255th kind cut in a session reading matter through a save and load)'
  ];
  passed.push(tiles.used + ' of ' + tiles.size + ' atlas tiles used');
  return wrong.length ? 'SELFTEST FAIL ' + wrong.join(', ') : 'SELFTEST PASS ' + passed.join(', ') + '; ' + grassed.cost;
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
  const wrong = [], was = Object.assign({}, breaking), picked = Object.assign({}, picks), bagWas = bag.length, at = () => blocks.list[world.get(tx, ty, tz)].name;
  const fresh = name => { placer.clear(tx, ty, tz, 'test'); placer.place(tx, ty, tz, name, 'test'); wearTick(60); };
  const dropped = () => bag.slice(bagWas).map(c => c.item).join(',');
  const rest = secs => { for (let t = 0; t < secs - 1e-9; t += 0.05) wearTick(0.05); };
  Object.assign(breaking, breakDefaults); Object.assign(picks, { loot: 'A', lands: 'B' });
  // A click with the pick, then the stages at their shares of its time, then taken, giving stone.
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
  if (!flashes.some(f => f.item === 'stone')) wrong.push('loot into the bag showed no count where it broke');
  // Let go at cobble: no healing for the wait, then back to the stage's start in its time, still cobble.
  fresh('stone'); placer.hold(tx, ty, tz, 'pickaxe', 0.75);
  const worn = placer.health(tx, ty, tz);
  rest(2.8);
  const waiting = placer.health(tx, ty, tz);
  rest(0.3);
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
  // A log breaks whole with the axe, giving a log and no bark.
  fresh('log');
  const log = placer.health(tx, ty, tz);
  if (!log || log.stages !== 1) wrong.push('a log breaks in stages: ' + JSON.stringify(log));
  placer.hold(tx, ty, tz, 'axe', 1.2);
  if (at() !== 'log') wrong.push('a log was ' + at() + ' before its time');
  placer.hold(tx, ty, tz, 'axe', 0.1);
  if (world.get(tx, ty, tz) !== AIR || !dropped().endsWith('log') || dropped().includes('bark')) wrong.push('a log broken gave ' + dropped());
  // Grass with the shovel at the least time: dirt at half way, grass again once its time comes with nothing on it, and
  // grass broken gives dirt.
  fresh('grass'); placer.hold(tx, ty, tz, 'shovel', 0.35);
  if (at() !== 'grass') wrong.push('grass was ' + at() + ' before half way');
  placer.hold(tx, ty, tz, 'shovel', 0.1);
  if (at() !== 'dirt') wrong.push('grass half way was ' + at());
  rest(breaking.healAfter + breaking.healTime + 0.5);
  if (at() !== 'dirt') wrong.push('dirt grew back too soon');
  wearTick(breaking.regrow);
  if (at() !== 'grass') wrong.push('dirt from grass never grew back: ' + at());
  placer.hold(tx, ty, tz, 'shovel', 0.9);
  if (world.get(tx, ty, tz) !== AIR || !dropped().endsWith('dirt')) wrong.push('grass broken gave ' + dropped());
  // Hand times: planks, sand and dirt at their own, sand whole.
  for (const [name, secs] of [['planks', 5], ['sand', 2.5], ['dirt', 2.5]]) {
    fresh(name);
    const h = placer.health(tx, ty, tz);
    if (!h || Math.abs(h.hand - secs) > 1e-9 || name === 'sand' && h.stages !== 1) wrong.push(name + ' by hand reads ' + JSON.stringify(h));
    placer.hold(tx, ty, tz, null, secs - 0.1);
    if (at() !== name) wrong.push(name + ' by hand was ' + at() + ' before ' + secs + ' s');
    placer.hold(tx, ty, tz, null, 0.2);
    if (world.get(tx, ty, tz) !== AIR || !dropped().endsWith(name)) wrong.push(name + ' by hand not broken in ' + secs + ' s, gave ' + dropped());
  }
  // A tool never under the least time; hardness by name.
  const seconds = name => { fresh(name); const h = placer.health(tx, ty, tz); return h && h.seconds; };
  const times = ['snow', 'leaves', 'stone', 'planks'].map(seconds);
  if ([0.8, 0.8, 1.5, 1.25].some((s, i) => Math.abs(s - times[i]) > 1e-9)) wrong.push('tool times for snow, leaves, stone, planks: ' + times.join(', '));
  const stone = placer.hardness('stone'), snow = placer.hardness('snow');
  if (!stone || stone.tool !== 'pickaxe' || stone.hand !== 6 || !snow || snow.hard !== 0.4 || placer.hardness('cotton_red') !== null) wrong.push('hardness by name: ' + JSON.stringify([stone, snow]));
  // Bare hands by kind: stone held at its stage, glass softer and broken. Slow: stone at its hand time.
  fresh('stone'); placer.hold(tx, ty, tz, null, 10);
  if (at() !== 'stone') wrong.push('bare hands by kind took stone to ' + at());
  fresh('glass'); placer.hold(tx, ty, tz, null, 1.9);
  if (world.get(tx, ty, tz) !== AIR) wrong.push('bare hands never broke glass');
  breaking.hands = 'slow';
  fresh('stone'); placer.hold(tx, ty, tz, null, 1.6);
  if (at() !== 'stone') wrong.push('bare hands took stone to ' + at() + ' in a pick\'s time');
  placer.hold(tx, ty, tz, null, 4.5);
  if (world.get(tx, ty, tz) !== AIR) wrong.push('bare hands never broke stone in its hand time');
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
  // Parts by matter: stone gives itself until its part is drawn, then rocks; what has no part gives itself.
  picks.loot = 'B';
  fresh('stone'); placer.hold(tx, ty, tz, 'pickaxe', 1.6);
  if (!dropped().endsWith('stone')) wrong.push('stone with its part not drawn gave ' + dropped());
  const rocksWas = catches.rocks; catches.rocks = rocksWas || { label: 'Rocks', icon: '' };
  fresh('stone'); placer.hold(tx, ty, tz, 'pickaxe', 1.6);
  if (!dropped().endsWith('rocks')) wrong.push('stone by matter gave ' + dropped());
  if (rocksWas) catches.rocks = rocksWas; else delete catches.rocks;
  // Grass's seeds come likelier the longer it has grown; what is not drawn is left out of a mix.
  const seedsWas = catches.seeds, diceWas = lootDice; catches.seeds = seedsWas || { label: 'Seeds', icon: '' }; lootDice = () => 0.2;
  const young = lootOf('grass', null, 0), grown = lootOf('grass', null, 1);
  lootDice = diceWas; if (seedsWas) catches.seeds = seedsWas; else delete catches.seeds;
  if (young.join() !== 'dirt' || grown.join() !== 'dirt,seeds') wrong.push('grass by age gave ' + young.join() + ' young and ' + grown.join() + ' grown');
  // A log gives itself, bark at times; leaves at times leave litter.
  const litterWas = catches.leaf_litter; catches.leaf_litter = litterWas || { label: 'Leaf litter', icon: '' };
  lootDice = () => 0.1; const barked = lootOf('log', null), littered = lootOf('leaves', null);
  lootDice = () => 0.5; const bare = lootOf('log', null);
  lootDice = diceWas; if (litterWas) catches.leaf_litter = litterWas; else delete catches.leaf_litter;
  if (barked.join() !== 'log,bark' || bare.join() !== 'log') wrong.push('a log by matter gave ' + barked.join() + ' and ' + bare.join());
  if (!littered.includes('leaf_litter')) wrong.push('leaves by matter gave ' + littered.join());
  fresh('planks'); placer.hold(tx, ty, tz, 'axe', 1.3);
  if (!dropped().endsWith('planks')) wrong.push('planks by matter gave ' + dropped());
  picks.loot = 'A';
  // Loot lying where it broke, gathered with the same kind beside it, falling to the ground, taken when walked to.
  picks.lands = 'A';
  const lyingWas = lying.length, bagNow = bag.length;
  fresh('stone'); placer.hold(tx, ty, tz, 'pickaxe', 1.6);
  placer.place(tx, ty, tz + 1, 'stone', 'test'); placer.hold(tx, ty, tz + 1, 'pickaxe', 1.6);
  const mine = lying.slice(lyingWas);
  if (bag.length !== bagNow || mine.length !== 1 || mine[0].item !== 'stone' || mine[0].n !== 2) wrong.push('loot lying: ' + JSON.stringify(mine.map(l => [l.item, l.n])) + ', bag ' + (bag.length - bagNow));
  else {
    lyingTick(0.05);
    if (!(mine[0].pos.y < ty + LIE)) wrong.push('loot in the air never fell');
    mine[0].pos.set(player.pos.x + 0.5, player.pos.y + 0.5, player.pos.z); lyingTick(0);
    if (!flight.on && (lying.includes(mine[0]) || bag.slice(bagNow).filter(c => c.item === 'stone').length !== 2)) wrong.push('loot walked to was not taken: ' + bag.slice(bagNow).map(c => c.item).join());
  }
  for (const l of lying.slice(lyingWas)) lyingGone(l);
  picks.lands = 'B';
  placer.clear(tx, ty, tz, 'test');
  Object.assign(breaking, was); Object.assign(picks, picked); drawBars();
  bag.length = bagWas; wearTick(60); flashTick(10);
  return wrong;
}
// Felling: a natural tree near her with leaves placed by hand beside its crown; its foot taken with the axe brings its
// logs and its own leaves into the bag, the placed leaves standing, tinted apart. Undone after.
function fellChecks() {
  const t = placer.tree(48);
  if (!t) return world.flat ? [] : ['no tree the seed grew within reach'];
  const wrong = [], undoWas = undos.length, bagWas = bag.length, crown = t.top + t.tall, leaf = blocks.byName.leaves.id, seed = seedWorld();
  const side = world.get(t.x, crown, t.z + 3) === AIR ? 3 : -3, mine = [t.x, crown, t.z + side];
  const ownLeaves = () => {
    let n = 0;
    for (let dx = -3; dx <= 3; dx++) for (let dz = -3; dz <= 3; dz++) for (let y = t.top - 2; y <= crown + 3; y++) {
      const id = world.get(t.x + dx, y, t.z + dz), away = Math.abs(dx) + Math.abs(dz) + Math.max(0, t.top + 1 - y, y - crown);
      if (away <= 3 && id !== AIR && LEAFY.test(blocks.list[id].name) && seed.get(t.x + dx, y, t.z + dz) === id) n++;
    }
    return n;
  };
  const before = ownLeaves();
  if (!placer.place(mine[0], mine[1], mine[2], 'leaves', 'test')) wrong.push('a leaf could not be placed beside the crown');
  if (!leafTones(blocks.byName.leaves) || !pageCells.placed(mine[0], mine[1], mine[2], leaf)) wrong.push('a placed leaf is not told from the seed\'s');
  if (pageCells.placed(t.x, crown + 1, t.z, world.get(t.x, crown + 1, t.z))) wrong.push('the crown\'s own top leaf reads as placed');
  placer.hold(t.x, t.top + 1, t.z, 'axe', 3, 'test');
  for (let y = t.top + 1; y <= crown; y++) if (world.get(t.x, y, t.z) !== AIR) wrong.push('the trunk stood at ' + (y - t.top) + ' up');
  const after = ownLeaves(), got = bag.slice(bagWas).map(c => c.item);
  if (before < 8 || after > 0) wrong.push('its own leaves were ' + before + ', then ' + after);
  if (world.get(mine[0], mine[1], mine[2]) !== leaf) wrong.push('the placed leaf went with the tree');
  if (got.filter(n => n === t.trunk || n === 'log_stripped').length !== t.tall || got.filter(n => LEAFY.test(n)).length < before) wrong.push('the bag got ' + got.join(','));
  while (undos.length > undoWas) if (!placer.undo('test')) break;
  bag.length = bagWas; wearTick(60);
  if (world.get(t.x, t.top + 1, t.z) !== world.id(t.trunk) || world.get(mine[0], mine[1], mine[2]) !== AIR) wrong.push('undoing it left the tree down');
  return wrong;
}
// Climbing (Medium 15): a floor cleared beside the player, a wall six high at its end with a ledge three deep at its
// top, cleared past their ends for a camera to see them side on; a spider in one lane, a fox in the other with a step of one block. Put back as it was after.
const climbing = { was: null, site: null, film: false };
// While the climbing site stands, the camera close beside the spider, side on, so its feet and its turn show.
function filmClimb() {
  const c = climbing.site && creatureList.get(climbing.site.spider); if (!c) return;
  const w = c.walker, at = new THREE.Vector3(w.x, w.y, w.z).addScaledVector(w.up, 0.15);
  camera.position.set(at.x - 1, at.y + 0.3, at.z - 3); camera.lookAt(at);
}
function climbScene(what, until) {
  if (what === 'build') {
    if (climbing.was) climbScene('clear');
    const X = Math.floor(player.pos.x) + 4, Y = Math.floor(player.pos.y), Z = Math.floor(player.pos.z), stone = blocks.byName.stone.id, was = [], pieces = new Set();
    for (let x = X; x <= X + 9; x++) for (let z = Z - 7; z <= Z + 3; z++) for (let y = Y - 1; y <= Y + 6; y++) {
      const lane = z >= Z - 3, wall = lane && x === X + 9 && y <= Y + 5, ledge = lane && y === Y + 5 && x >= X + 6, step = x === X + 4 && z >= Z + 2 && y === Y;
      was.push([x, y, z, world.get(x, y, z)]);
      world.set(x, y, z, y === Y - 1 || wall || ledge || step ? stone : AIR, 'test');
      pieces.add(Math.floor(x / CHUNK) + ',' + Math.floor(y / CHUNK) + ',' + Math.floor(z / CHUNK));
    }
    climbing.was = { cells: was, pieces };
    for (const k of pieces) { const [cx, cy, cz] = k.split(',').map(Number); meshChunk(cx, cy, cz); }
    const spider = placer.creature('spider', X + 1.5, Z - 1.5, 90, true), fox = placer.creature('fox', X + 1.5, Z + 2.5, 90, true);
    if (spider != null) creatureList.get(spider).walker.place(X + 1.5, Y, Z - 1.5, Math.PI / 2);
    if (fox != null) creatureList.get(fox).walker.place(X + 1.5, Y, Z + 2.5, Math.PI / 2);
    placer.stand(X - 3.5, Z + 0.5, 90, 14);
    climbing.site = { X, Y, Z, spider, fox }; climbing.film = true; document.body.classList.add('filming');
    return Object.assign({}, climbing.site);
  }
  if (what === 'run') {
    const s = climbing.site, c = s && creatureList.get(s.spider); if (!c) return null;
    const w = c.walker, done = {
      near: () => w.x - s.X > 7.3, turning: () => w.up.y < 0.75, wall: () => w.up.y < 0.05, mid: () => w.y - s.Y > 2.5,
      corner: () => w.up.y < -0.45, ceiling: () => w.up.y < -0.9, falling: () => w.falling && w.y - s.Y < 2.5,
      landed: () => !w.falling && w.up.y > 0.999
    }[until] || (() => false);
    if (until === 'falling' && !w.falling) placer.creatureHit(s.spider, { stagger: 0.9 });
    let t = 0;
    for (; t < 40 && !done(); t += 1 / 30) placer.creatureStep(s.spider, 1 / 30);
    const u = w.up;
    return { ok: done(), seconds: +t.toFixed(2), at: [c.walker.x - s.X, c.walker.y - s.Y, c.walker.z - s.Z].map(v => +v.toFixed(2)), up: [u.x, u.y, u.z].map(v => +v.toFixed(2)) };
  }
  if (what === 'clear') {
    const s = climbing.site;
    if (s) { if (s.spider != null) placer.creatureGone(s.spider); if (s.fox != null) placer.creatureGone(s.fox); }
    if (climbing.was) {
      for (const [x, y, z, b] of climbing.was.cells) world.set(x, y, z, b, 'test');
      for (const k of climbing.was.pieces) { const [cx, cy, cz] = k.split(',').map(Number); meshChunk(cx, cy, cz); }
    }
    climbing.was = climbing.site = null; climbing.film = false; document.body.classList.remove('filming'); drawMap();
    return true;
  }
  return null;
}
placer.climbScene = (what, until) => climbScene(String(what), String(until || ''));
// The spider walks to the wall, turns onto it never faster than its turn, climbs, turns onto the ledge's underside,
// holds a small stagger and lets go at a big one, falling to the floor upright; the fox steps up the one block level and
// never climbs; Can climb set per kind; a flinch stops an attack.
function climbChecks() {
  const wrong = [], kindsWas = JSON.stringify(kindSet), s = climbScene('build');
  if (s.spider == null || s.fox == null) { climbScene('clear'); return ['the spider or the fox was not set down']; }
  const sp = creatureList.get(s.spider).walker, fx = creatureList.get(s.fox).walker, fmt = v => [v.x, v.y, v.z].map(n => n.toFixed(2)).join(' ');
  let jump = 0;
  const run = (id, w, secs, until, each) => {
    for (let t = 0; t < secs; t += 1 / 30) {
      const was = w.up; placer.creatureStep(id, 1 / 30); jump = Math.max(jump, was.angleTo(w.up));
      if (each) each(); if (until && until()) return true;
    }
    return false;
  };
  if (!run(s.spider, sp, 40, () => sp.up.y < 0.05)) wrong.push('the spider never turned onto the wall: up ' + fmt(sp.up) + ' at ' + (sp.x - s.X).toFixed(2));
  if (!run(s.spider, sp, 40, () => sp.up.y < -0.9)) wrong.push('the spider never reached the ledge: up ' + fmt(sp.up) + ', ' + (sp.y - s.Y).toFixed(2) + ' up');
  else if (sp.y - s.Y < 4.5) wrong.push('the spider turned to the ceiling at ' + (sp.y - s.Y).toFixed(2) + ' up');
  if (jump > 2.2 / 30 + 1e-3) wrong.push('the spider turned ' + jump.toFixed(3) + ' rad in one step');
  const small = placer.creatureHit(s.spider, { stagger: 0.2 }), big = placer.creatureHit(s.spider, { stagger: 0.9 });
  if (!small || small.got !== 'held' || !big || big.got !== 'fell') wrong.push('staggers gave ' + JSON.stringify([small, big]));
  // From the let-go to set down, no part of it inside a block: its body round its middle, low and up its up, each knee, and
  // each foot drawn back a little toward its hip (a foot on a face touches it).
  const inBlock = () => {
    const p = sp.parts(), hit = [], solid = v => world.solid(Math.floor(v.x), Math.floor(v.y), Math.floor(v.z));
    const test = (name, v) => { if (solid(v)) hit.push([name, v]); };
    for (const dy of [0.05, p.r]) for (const [dx, dz] of [[0, 0], [p.r * 0.9, 0], [-p.r * 0.9, 0], [0, p.r * 0.9], [0, -p.r * 0.9]]) test('body', p.at.clone().addScaledVector(sp.up, dy).add(new THREE.Vector3(dx, 0, dz)));
    p.knees.forEach((k, i) => test('knee ' + i, k));
    p.feet.forEach((f, i) => test('foot ' + i, f.clone().lerp(p.at.clone().addScaledVector(sp.up, p.r), 0.05)));
    return hit;
  };
  const inside = new Map(), upright = () => !sp.falling, seen = () => inBlock().forEach(([h, v]) => { if (!inside.has(h)) inside.set(h, h + ' at ' + [v.x - s.X, v.y - s.Y, v.z - s.Z].map(n => n.toFixed(2)).join(' ') + ', body ' + [sp.x - s.X, sp.y - s.Y].map(n => n.toFixed(2)).join(' ') + ', up ' + fmt(sp.up) + (sp.falling ? ' falling' : ' down')); });
  if (!run(s.spider, sp, 6, upright, seen)) wrong.push('the spider never landed');
  if (inside.size) wrong.push('the spider went into a block falling or landing: ' + [...inside.values()].join(', '));
  if (Math.abs(sp.y - s.Y) > 0.05 || sp.up.y < 0.999) wrong.push('the spider landed at ' + (sp.y - s.Y).toFixed(2) + ', up ' + fmt(sp.up));
  let high = -Infinity, tilt = 0, far = -Infinity;
  run(s.fox, fx, 25, () => fx.x > s.X + 6, () => { high = Math.max(high, fx.y); tilt = Math.max(tilt, 1 - fx.up.y); });
  run(s.fox, fx, 12, null, () => { far = Math.max(far, fx.x); tilt = Math.max(tilt, 1 - fx.up.y); });
  if (Math.abs(high - (s.Y + 1)) > 0.05) wrong.push('the fox topped out ' + (high - s.Y).toFixed(2) + ' over its floor, not 1');
  if (tilt > 1e-6) wrong.push('the fox tilted ' + tilt.toFixed(4));
  if (far > s.X + 9 - 0.1) wrong.push('the fox went up the wall to ' + (far - s.X).toFixed(2));
  placer.creatureKind('fox', { climb: true });
  if (!fx.climb) wrong.push('Can climb on for foxes left this fox off');
  placer.creatureKind('fox', { climb: false });
  climbScene('clear');
  const b = placer.creature('body', undefined, undefined, 0, true);
  if (b != null) {
    placer.playClip(b, 'attack', 1);
    const f = placer.creatureHit(b, { flinch: true });
    if (!f || f.stopped !== 1) wrong.push('a flinch stopped ' + JSON.stringify(f));
    placer.creatureGone(b);
  } else wrong.push('no body to flinch');
  for (const k of Object.keys(kindSet)) delete kindSet[k];
  Object.assign(kindSet, JSON.parse(kindsWas));
  try { localStorage.setItem('placer.creatureKinds', kindsWas); } catch (e) {}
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

// Pieces, moved on the way a frame moves them: the sample oven set down in the air; Interact opening its door (lifted while it swings, flat after) and
// shutting it; a door over a block standing apart; a pot set by hand firing Item placed and taken back; a creature
// using it; saved and loaded; broken whole in one undo step, its blocks back after as plain blocks.
// Named states (Medium 20): curtains Half and Open standing apart, Closed as blocks; a door to 40 percent by its panel's
// graph, then 100; the small door in a gate leaf opening alone, the leaf opening with it riding; a post asking on the
// Use card, a name on it played, a click off it closing it.
function statesChecks() {
  const wrong = [], s = placer.stateSamples(), run = n => { for (let i = 0; i < n; i++) pieceTick(0.1); };
  const bx = Math.floor(player.pos.x) + 6, bz = Math.floor(player.pos.z) + 12, by = Math.floor(player.pos.y) + 60;
  const wipe = () => { for (let x = bx - 2; x <= bx + 14; x++) for (let y = by; y <= by + 3; y++) for (let z = bz - 10; z <= bz + 1; z++) { const k = x + ',' + y + ',' + z; world.set(x, y, z, AIR, 'test'); if (world.bits.has(k)) { world.fill(x, y, z, null, 'test'); meshBits(k); } } };
  const has = (x, y, z) => world.bits.has([bx + x, by + y, bz + z].join());
  wipe();
  const cid = placer.piece(s.Curtains, bx, by, bz, 0), cr = pieceList.get(cid);
  if (!cr) wrong.push('the curtains set down');
  else {
    placer.pieceState(cid, 'Half'); run(2);
    const half = !!cr.standing && !has(1, 0, 0) && !has(2, 0, 0) && JSON.stringify(cr.pose.L2) === '[0,180,0]' && JSON.stringify(cr.pose.L1) === '[0,0,0]' && cr.state === 'Half';
    placer.pieceState(cid, 'Open'); run(2);
    const open = !!cr.standing && JSON.stringify(cr.pose.R1) === '[0,180,0]';
    placer.pieceState(cid, 'Closed'); run(2);
    const shut = !cr.standing && [1, 2, 3, 4].every(x => has(x, 0, 0) && has(x, 1, 0));
    if (!half || !open || !shut) wrong.push('curtains to their states: ' + [half, open, shut].join(' ') + ' ' + JSON.stringify(cr.pose));
  }
  const did = placer.piece(s.Door, bx + 7, by, bz, 0), dr = pieceList.get(did), pid = placer.piece(s.Panel, bx + 11, by, bz, 0), pr = pieceList.get(pid), g = graphLib.get('Panel');
  if (!dr || !pr || !g || !pr.brain) wrong.push('the door and its panel set down with the graph of the panel');
  else {
    g.pages[0].nodes.find(n => n.type === 'setamount').set.piece = dr.ref;
    placer.interact(bx + 11, by + 1, bz, 'player'); run(12);
    const part = !!dr.standing && Math.abs(dr.pose.door[1] - 36) < 0.01;
    placer.pieceAmount(did, 'door', 100); run(12);
    const full = !dr.standing && dr.pose.door[1] === 90 && has(8, 0, -1) && !has(8, 0, 0);
    if (!part || !full) wrong.push('the door to 40 and 100 percent: ' + [part, full].join(' ') + ' ' + JSON.stringify(dr.pose) + ' ' + dr.ref);
  }
  const gid = placer.piece(s.Gate, bx, by, bz - 6, 0), gr = pieceList.get(gid);
  if (!gr) wrong.push('the gate set down');
  else {
    placer.interact(bx + 3, by, bz - 6, 'player'); run(12);
    const door = gr.pose['side door'] && gr.pose['side door'][1] === -90 && !(gr.pose['left leaf'] || [0, 0, 0])[1];
    placer.interact(bx + 1, by, bz - 6, 'player'); run(12);
    const leaves = gr.pose['left leaf'] && gr.pose['left leaf'][1] === -90 && gr.pose['right leaf'][1] === 90 && gr.pose['side door'][1] === -90;
    placer.interact(bx, by + 1, bz - 6, 'player');
    const asked = JSON.stringify(placer.useCard());
    const pickGate = useCard.el && useCard.el.querySelector('[data-use="0"]'); if (pickGate) pickGate.click(); run(12);
    const picked = placer.useCard() === null && gr.pose['left leaf'][1] === 0;
    placer.interact(bx + 5, by + 3, bz - 6, 'player'); const again = !!placer.useCard();
    document.body.dispatchEvent(new MouseEvent('mousedown', { bubbles: true })); const off = placer.useCard() === null;
    if (!leaves || !door || asked !== '["Gate","Side door"]' || !picked || !again || !off) wrong.push('the gate by the part clicked and the Use card: ' + [leaves, door, asked, picked, again, off].join(' ') + ' ' + JSON.stringify(gr.pose));
  }
  for (const r of [cr, dr, pr, gr]) if (r) pieceForget(r);
  wipe(); useCardOpen(null);
  for (const k of ['Curtains', 'Door', 'Panel', 'Gate']) { const kind = pieceKind(k); clipLib.delete(kind); clipSeeds.delete(kind); stateLib.delete(kind); stateSeeds.delete(kind); pieceKinds.delete(kind); }
  graphLib.delete('Panel');
  return wrong;
}
// Press zones: console buttons right clicked work what its graph names; the 2mc cap (64 bits a layer) two layers in,
// then back; the light only cap lit; the toggle held in and lit, its on and off opening and shutting the gate; the oven
// door opened and shut by a right click.
function consoleChecks() {
  const wrong = [], s = placer.stateSamples(), run = n => { for (let i = 0; i < n; i++) pieceTick(0.1); };
  const bx = Math.floor(player.pos.x) + 6, bz = Math.floor(player.pos.z) + 12, by = Math.floor(player.pos.y) + 60;
  const wipe = () => { for (let x = bx - 2; x <= bx + 18; x++) for (let y = by; y <= by + 3; y++) for (let z = bz - 6; z <= bz + 1; z++) { const k = x + ',' + y + ',' + z; world.set(x, y, z, AIR, 'test'); if (world.bits.has(k)) { world.fill(x, y, z, null, 'test'); meshBits(k); } } };
  wipe();
  const ids = [placer.piece(s.Curtains, bx, by, bz, 0), placer.piece(s.Door, bx + 7, by, bz, 0), placer.piece(s.Gate, bx + 11, by, bz, 0), placer.piece(s.Console, bx + 7, by, bz - 4, 0)];
  const [cr, dr, gr, kr] = ids.map(id => pieceList.get(id)), g = graphLib.get('Console');
  const ov = pieceList.get(placer.piece(placer.pieceSample('selftest_press_oven', true), bx + 15, by, bz - 5, 0));
  if (!cr || !dr || !gr || !kr || !g || !pieceBrain(kr)) wrong.push('the console and what it works set down with its graph');
  else {
    const to = { 'Curtains 1': cr.ref, 'Door 1': dr.ref, 'Gate 1': gr.ref };
    for (const n of g.pages[0].nodes) if (to[n.set.piece]) n.set.piece = to[n.set.piece];
    const zi = name => kr.zones.findIndex((z, k) => zoneName(z, k) === name), cell = name => pieceZoneCells(kr, zi(name))[0];
    const press = name => placer.interact(...cell(name), 'player'), look = name => placer.pressOf(kr.id, name);
    const colour = CONSOLE_BUTTONS.reduce((o, b) => Object.assign(o, { [b.name]: [b.colour, b.colour + 0x101010] }), {});
    const layer = (name, z, cap) => { const grid = world.bits.get(cell(name).join()); let n = 0; if (grid) for (let y = 0; y < BITS; y++) for (let x = 0; x < BITS; x++) { const v = grid[bitAt(x, y, z)]; if (v && (!cap || colour[name].includes(v & 0xffffff))) n++; } return n; };
    // One panel face 2 bits in: a 1 bit cap is layer 1, the 2mc cap layers 0 and 1, the panel from layer 2.
    press('Curtains open'); const o1 = look('Curtains open').k === 1 && layer('Curtains open', 1) === 0 && layer('Curtains open', 2, true) === 64; run(14);
    const open = o1 && cr.state === 'Open' && look('Curtains open').k === 0 && layer('Curtains open', 1, true) === 64 && layer('Curtains open', 0) === 0;
    press('Curtains half'); const h1 = look('Curtains half'), lit = h1.lit && h1.k === 0 && layer('Curtains half', 1) === 64 && layer('Curtains half', 1, true) === 0; run(14);
    const half = lit && cr.state === 'Half' && !look('Curtains half').lit && layer('Curtains half', 1, true) === 64;
    const rest2 = [0, 1, 2].map(z => layer('Door 40', z, true)).join();
    press('Door 40'); const in2 = [0, 1, 2, 3].map(z => layer('Door 40', z, true)).join(), deep = look('Door 40').k === 2; run(14);
    const sank = rest2 === '64,64,0' && in2 === '0,0,64,64' && deep && Math.abs(dr.pose.door[1] - 36) < 0.01 && [0, 1, 2].map(z => layer('Door 40', z, true)).join() === rest2;
    press('Gate'); run(14); const t1 = look('Gate'), on = t1.on && t1.lit && t1.k === 1 && gr.pose['left leaf'][1] === -90 && gr.pose['right leaf'][1] === 90;
    press('Gate'); run(14); const t2 = look('Gate'), off = !t2.on && !t2.lit && t2.k === 0 && Math.abs(gr.pose['left leaf'][1]) < 0.01 && Math.abs(gr.pose['right leaf'][1]) < 0.01;
    press('Door shut'); run(14); press('Curtains shut'); run(14);
    const shut = Math.abs(dr.pose.door[1]) < 0.01 && cr.state === 'Closed';
    if (!open || !half || !sank || !on || !off || !shut) wrong.push('the console buttons: ' + [open, half, sank, rest2, in2, on, off, shut].join(' ') + ' ' + JSON.stringify([cr.pose, dr.pose, gr.pose]));
  }
  if (!ov) wrong.push('the oven set down beside the console');
  else {
    const i = ov.zones.findIndex(z => z.name === 'Door'), use = () => { placer.use(...pieceZoneCells(ov, i)[0], null); run(12); return ov.pose.door ? ov.pose.door[0] : 0; };
    const a = use(), b = use();
    if (a !== 90 || b !== 0 || !(ov.presses && ov.presses[i])) wrong.push('the oven door by a right click on its Press zone: ' + [a, b].join(' '));
  }
  for (const r of [cr, dr, gr, kr, ov]) if (r) pieceForget(r);
  wipe();
  for (const k of ['Curtains', 'Door', 'Panel', 'Gate', 'Console', 'selftest_press_oven']) { const kind = pieceKind(k); clipLib.delete(kind); clipSeeds.delete(kind); stateLib.delete(kind); stateSeeds.delete(kind); pieceKinds.delete(kind); }
  for (const n of ['Panel', 'Console', 'selftest_press_oven']) graphLib.delete(n);
  return wrong;
}
// Editor checks (chapter 60): its icon; a right click with it opening the menu with Connected, an empty hand without;
// the held copy saved, unsaved edits dropped; connecting, Cancel and x; Send message by kind and type, to the chat and
// console; plain refIDs and two lines; a controller opening two ovens; names, refIDs, links and graphs kept.
function editorChecks() {
  const wrong = [], run = n => { for (let i = 0; i < n; i++) pieceTick(0.1); };
  const bx = Math.floor(player.pos.x) - 16, bz = Math.floor(player.pos.z) + 14, by = Math.floor(player.pos.y) + 66;
  const wipe = () => { for (let x = bx - 2; x <= bx + 16; x++) for (let y = by; y <= by + 4; y++) for (let z = bz - 4; z <= bz + 3; z++) { const k = x + ',' + y + ',' + z; world.set(x, y, z, AIR, 'test'); if (world.bits.has(k)) world.fill(x, y, z, null, 'test'); } };
  wipe();
  const it = items[EDITOR - ITEM], icon = !!it && it.name === 'editor' && it.folder === 'Tools' && /^data:image\/png/.test(it.icon) && it.icon.length > 600;
  if (!icon) wrong.push('the Editor item and its icon');
  const s = placer.stateSamples(), ob = placer.pieceSample('Oven', true), ovenWas = graphLib.get('Oven'), keep = [state.slot, state.handItem];
  attachGraph(ovenGraph('Oven', pieceKind('Oven')));
  const ids = [placer.piece(ob, bx, by, bz, 0), placer.piece(ob, bx + 3, by, bz, 0), placer.piece(s.Door, bx + 6, by, bz, 0), placer.piece(s.Console, bx + 10, by, bz, 2)];
  let [a, b, d, k] = ids.map(id => pieceList.get(id));
  const kindGraph = graphLib.get('Oven'), kindNodes = kindGraph ? kindGraph.pages[0].nodes.length : 0;
  if (!a || !b || !d || !k || !kindGraph) wrong.push('the ovens, the door and the console set down');
  else {
    const heads = () => [...itemMenu.root.querySelectorAll('.ph b')].map(h => h.textContent);
    // Plain refIDs, one more each; the two lines.
    const refs = b.refId === a.refId + 1 && d.refId === a.refId + 2 && k.refId === a.refId + 3 && entLine(a) === 'Cooking Oven ' + a.refId && entLine(d) === 'Door ' + d.refId;
    const lines1 = entHtml(a) === '<span class="en"><i>Cooking Oven ' + a.refId + '</i></span>';
    // An empty hand: the menu with no Connected; the Editor: Connected, its title the two lines.
    handHold(null); itemMenuOpen(a); const emptyMenu = itemMenuShown() && !heads().includes('Connected');
    handHold('pot'); itemMenuOpen(a); const potMenu = itemMenuShown() && !heads().includes('Connected'); itemMenuOpen(null);
    handHold('editor'); itemMenuOpen(null); const inHand = editorInHand() && state.handItem === EDITOR;
    editorClick(a, false); const edMenu = itemMenuShown() && heads().includes('Connected') && itemMenu.root.querySelector('.tt .en i').textContent === entLine(a);
    itemMenuOpen(null);
    // Its graph held on a copy: an edit closed unsaved is dropped; one saved goes to the piece with its name.
    editorClick(a, true); const held = blueprinting.on && !!blueprinting.held && blueprinting.st.graph !== kindGraph && !a.graph;
    blueprinting.add('say', 300, 1000); blueprinting.close();
    const dropped = !a.graph && kindGraph.pages[0].nodes.length === kindNodes && !blueprinting.held;
    editorClick(a, true); blueprinting.add('say', 300, 1000);
    const bq = q => document.querySelector('#bpw [data-a="' + q + '"]');
    const flagBefore = !!(a.brain || pieceBrain(a)) && (a.brain.setVar('cooking', true), true);
    bq('hname').value = 'Kitchen oven'; bq('hsave').click();
    const flagKept = flagBefore && a.brain.vars.get('cooking') === true; a.brain.setVar('cooking', false);
    const saved = flagKept && !!a.graph && a.graph.pages[0].nodes.length === kindNodes + 1 && a.label === 'Kitchen oven' && !!a.brain && a.brain.graph === a.graph && kindGraph.pages[0].nodes.length === kindNodes;
    const lines2 = entHtml(a) === '<span class="en"><b>Kitchen oven</b><i>Cooking Oven ' + a.refId + '</i></span>';
    // The Branch's i dot in the held graph: closed unsaved dropped, saved kept with the graph.
    const dot = go => { const d = document.querySelector('#bpw .nd[data-id="4"] [data-exp="kind"]'); if (d) d.click(); go(); return !!d; };
    const branchOf = () => a.graph.pages[0].nodes.find(n => n.id === 4);
    editorClick(a, true); const dot0 = dot(() => blueprinting.close()), dotDropped = !branchOf().exp;
    editorClick(a, true); dot(() => bq('hsave').click()); const exposed = dot0 && dotDropped && JSON.stringify(branchOf().exp) === '["kind"]';
    delete branchOf().exp; a.brain = null; editorClick(a, true);
    // New connection: Blueprinting shut, the next Shift+right click on another piece the card; Cancel, then Connect.
    bq('hlink').click(); const armed = !blueprinting.on && entities.from === a.id;
    editorClick(b, true); const card = linkCardShown() && linkCard.el.textContent.includes('Connect to') && linkCard.el.querySelector('[data-link] .en b').textContent === 'Kitchen oven';
    [...linkCard.el.querySelectorAll('button')].find(x => !x.dataset.link).click();
    const cancelled = !linkCardShown() && entities.from == null && !a.links.length && !b.links.length;
    entities.from = a.id; editorClick(b, true); linkCard.el.querySelector('[data-link]').click();
    const joined = !linkCardShown() && a.links.includes(b.refId) && b.links.includes(a.refId);
    linkMake(a, d); linkMake(a, k);
    editorClick(a, false); const rows = () => itemMenu.root.querySelectorAll('.lk').length, three = rows() === 3;
    itemMenu.root.querySelector('[data-unlink="' + d.refId + '"]').click();
    const unlinked = rows() === 2 && !a.links.includes(d.refId) && !d.links.includes(a.refId); itemMenuOpen(null); linkMake(a, d);
    // Send message: no filter, the kind, the kind and type; Message received with its text and sender.
    const shut = () => { for (const r of [a, b]) { pieceState(r.id, 'Shut'); if (r.brain) r.brain.setVar('open', false); } run(3); };
    const opened = r => JSON.stringify(r.pose) === '{"door":[90,0,0]}';
    const sent = [entSend(a.id, 'Network', 'Open', '', ''), (run(3), opened(b))];
    const got = b.brain && b.brain.lastOut.get(14), heard = !!got && got.text === 'Open' && got['from name'] === 'Kitchen oven' && got.kind === 'Cooking' && got.refID === a.refId;
    shut(); sent.push(entSend(a.id, 'Network', 'Open', 'Cooking', ''), (run(3), opened(b)));
    shut(); sent.push(entSend(a.id, 'Network', 'Open', 'cooking', 'Door'), entSend(a.id, 'Network', 'Open', 'Cooking', 'Oven'));
    const fake = { host: pieceHost, self: a.id, set: q => ({ target: 'Network', kind: 'Cooking', type: 'Oven' })[q], in: () => 'Open', out(o) { fake.o = o; }, seen() {} };
    NODES.sendmsg.run(fake); run(3);
    const network = sent.join() === [linksOf(a).filter(r => r.brain).length, true, 1, true, 0, 1].join() && heard && fake.o.sent === 1 && opened(b);
    shut();
    entSend(a.id, 'Chat', 'Hello', '', ''); entSend(a.id, 'Console', 'Hi', '', '');
    const chatted = chat.lines[chat.lines.length - 1].text === 'Kitchen oven: Hello' && document.getElementById('chat').textContent.includes('Kitchen oven: Hello') && consoleLines[consoleLines.length - 1] === 'Kitchen oven: Hi';
    chat.lines.length = 0; chatDraw();
    // A controller: its button sending Open to every Cooking Oven connected; both open.
    k.zones[0].name = 'Ovens on'; k.graph = controllerGraph('Console', k.kind, 'Ovens on'); k.brain = null; pieceBrain(k);
    linkMake(k, b); placer.interact(...pieceZoneCells(k, 0)[0], 'player'); run(14);
    const both = opened(a) && opened(b); shut();
    // Kept with the world: names, refIDs, links and the piece's own graph.
    const want = JSON.stringify([a, b, d, k].map(r => [r.refId, r.label, r.links.slice().sort(), r.graph ? r.graph.pages[0].nodes.length : 0])), next = entities.next;
    placer.load(placer.save());
    [a, b, d, k] = [a, b, d, k].map(r => entByRef(r.refId));
    const kept = !!a && !!b && !!d && !!k && JSON.stringify([a, b, d, k].map(r => [r.refId, r.label, r.links.slice().sort(), r.graph ? r.graph.pages[0].nodes.length : 0])) === want && entities.next === next && a.brain && a.brain.graph === a.graph;
    const tests = { refs, lines1, emptyMenu, potMenu, exposed, inHand, edMenu, held, dropped, saved, lines2, armed, card, cancelled, joined, three, unlinked, network, chatted, both, kept };
    const bad = Object.keys(tests).filter(t => !tests[t]); if (bad.length) wrong.push(bad.join(' ') + ' ' + want);
  }
  handHold(null); state.slot = keep[0]; state.handItem = keep[1]; drawBars(); entities.from = null; linkCardOpen(null); itemMenuOpen(null); if (blueprinting.on) blueprinting.close();
  for (const r of [a, b, d, k]) if (r && pieceList.has(r.id)) pieceForget(r);
  if (ovenWas) attachGraph(ovenWas);
  wipe();
  for (const q of ['Curtains', 'Door', 'Panel', 'Gate', 'Console']) { const kind = pieceKind(q); clipLib.delete(kind); clipSeeds.delete(kind); stateLib.delete(kind); stateSeeds.delete(kind); pieceKinds.delete(kind); }
  for (const n of ['Panel', 'Console']) graphLib.delete(n);
  return wrong;
}
// Medium 22 checks, on stone laid in the air and taken as ground: a source's flow 7 cells out, levels 1 to 7 and none
// past; it drained when the source goes; a trench holding it; water off a ledge falling, then spreading; sand placed in
// the air settling; a block placed floating staying; a beam cut from its pillar staying where it is.
function fallChecks() {
  const wrong = [], held = [fall.hold, waterSim.hold], stone = blocks.byName.stone.id;
  const bx = Math.floor(player.pos.x) - 9, bz = Math.floor(player.pos.z) - 9, by = Math.floor(player.pos.y) + 70;
  fall.hold = waterSim.hold = fall.quiet = true; fall.queue.length = 0; waterSim.due.clear();
  const wipe = () => { for (let x = bx - 1; x <= bx + 19; x++) for (let y = by - 1; y <= by + 8; y++) for (let z = bz - 1; z <= bz + 19; z++) { const k = cellKey(x, y, z); if (world.get(x, y, z) !== AIR || world.bits.has(k)) world.fill(x, y, z, null, 'test'); } };
  const ground = (x, y, z) => { world.set(x, y, z, stone, 'test'); world.built.delete(cellKey(x, y, z)); };
  const flow = n => { for (let i = 0; i < n; i++) if (!waterTick()) break; };
  const drop = n => { for (let i = 0; i < n; i++) fallStep(1 / 30); };
  const wet = () => { let n = 0; for (let x = bx - 1; x <= bx + 19; x++) for (let y = by; y <= by + 4; y++) for (let z = bz - 1; z <= bz + 19; z++) if (levelAt(x, y, z) != null) n++; return n; };
  wipe(); for (let x = bx; x <= bx + 18; x++) for (let z = bz; z <= bz + 18; z++) ground(x, by, z);
  const cx = bx + 9, cz = bz + 9, y = by + 1;
  placer.place(cx, y, cz, 'water', 'you'); flow(40);
  const levels = [1, 2, 3, 4, 5, 6, 7, 8].map(d => levelAt(cx + d, y, cz)), corner = levelAt(cx + 3, y, cz + 3);
  if (levels.slice(0, 7).join() !== '1,2,3,4,5,6,7' || levels[7] != null || corner !== 6) wrong.push('the flow from a source: ' + JSON.stringify(levels) + ' ' + corner);
  placer.clear(cx, y, cz, 'you'); flow(40);
  if (wet()) wrong.push('the flow drained when its source went: ' + wet() + ' left');
  for (let x = cx - 1; x <= cx + 12; x++) { ground(x, y, cz - 1); ground(x, y, cz + 1); } ground(cx - 1, y, cz);
  placer.place(cx, y, cz, 'water', 'you'); flow(40);
  const along = [7, 8].map(d => levelAt(cx + d, y, cz)); let outside = 0;
  for (let x = bx; x <= bx + 18; x++) for (let z = bz; z <= bz + 18; z++) if (Math.abs(z - cz) > 1 && levelAt(x, y, z) != null) outside++;
  if (along[0] !== 7 || along[1] != null || outside) wrong.push('the trench holding it: ' + JSON.stringify(along) + ' ' + outside + ' outside');
  placer.clear(cx, y, cz, 'you'); flow(40);
  for (let x = cx - 1; x <= cx + 12; x++) for (const z of [cz - 1, cz + 1]) world.fill(x, y, z, null, 'test'); world.fill(cx - 1, y, cz, null, 'test');
  ground(cx, y, cz); placer.place(cx, y + 1, cz, 'water', 'you'); flow(40);
  const ledge = [levelAt(cx + 1, y + 1, cz), levelAt(cx + 1, y, cz), levelAt(cx + 2, y, cz)];
  if (JSON.stringify(ledge) !== '[1,8,1]') wrong.push('water off a ledge falling, then spreading: ' + JSON.stringify(ledge));
  placer.clear(cx, y + 1, cz, 'you'); flow(40); world.fill(cx, y, cz, null, 'test');
  const sx = bx + 3, sz = bz + 3;
  placer.place(sx, y + 5, sz, 'sand', 'you'); drop(1);
  const moving = fall.bodies.length === 1 && world.get(sx, y + 5, sz) === AIR; drop(60);
  if (!moving || fall.bodies.length || world.get(sx, y, sz) !== blocks.byName.sand.id) wrong.push('sand placed in the air settling: ' + moving + ' ' + world.get(sx, y, sz));
  const pz = bz + 14, planks = blocks.byName.planks.id;
  placer.place(bx + 12, y + 5, bz + 3, 'stone', 'you'); placer.place(bx + 13, y + 5, bz + 3, 'stone', 'you'); placer.clear(bx + 12, y + 5, bz + 3, 'you'); drop(30);
  if (fall.bodies.length || world.get(bx + 13, y + 5, bz + 3) !== stone) wrong.push('a block placed floating staying');
  const rx = bx + 6;
  for (const at of [[rx, y, pz], [rx, y + 1, pz], [rx, y + 2, pz], [rx + 1, y + 2, pz]]) placer.place(...at, 'planks', 'you');
  placer.clear(rx, y + 1, pz, 'you'); drop(30);
  if (fall.bodies.length || world.get(rx + 1, y + 2, pz) !== planks) wrong.push('a beam cut from its pillar staying where it is');
  wipe(); for (const b of [...fall.bodies]) { scene.remove(b.obj); } fall.bodies.length = 0; fall.queue.length = 0; waterSim.due.clear();
  for (let cx = Math.floor((bx - 2) / CHUNK); cx <= Math.floor((bx + 20) / CHUNK); cx++) for (let cy = Math.floor((by - 2) / CHUNK); cy <= Math.floor((by + 9) / CHUNK); cy++) for (let cz = Math.floor((bz - 2) / CHUNK); cz <= Math.floor((bz + 20) / CHUNK); cz++) meshChunk(cx, cy, cz);
  [fall.hold, waterSim.hold] = held; fall.quiet = false;
  return wrong;
}
// Medium 23 checks, in the air high over the player with the world held: crouching at a ledge, falls, breath, lava,
// healing, hunger, starving, coming back at the spawn, the varied diet, eating from the hand, kept with the world.
function lifeChecks() {
  const wrong = [], was = { pos: player.pos.clone(), yaw: player.yaw, pitch: player.pitch, eye: player.eye, phys: physics.on, keys: [...keys], bag: bag.slice(), hand: state.handItem, slot: state.slot, cre: localStorage.getItem('placer.creative'), life: JSON.parse(JSON.stringify(life)) };
  localStorage.removeItem('placer.creative'); physics.on = true; life.force = true;
  const stone = blocks.byName.stone.id, bx = Math.floor(player.pos.x) + 3, bz = Math.floor(player.pos.z) + 3, by = Math.floor(player.pos.y) + 90;
  const cells = [], put = (x, y, z, b) => { cells.push([x, y, z]); world.set(x, y, z, b, 'test'); };
  const fresh = () => Object.assign(life, { hp: lifeMost(), food: LIFE.food, breath: LIFE.breath, t: 0, heal: 0, starve: 0, sting: LIFE.lavaEvery, choke: 0, top: null, ate: [] });
  const go = (secs, ...held) => { keys.clear(); for (const k of held) keys.add(k); for (let i = 0; i < secs * 30; i++) move(1 / 30); keys.clear(); };
  const steps = secs => { for (let i = 0; i < Math.round(secs * 30); i++) lifeStep(1 / 30); };
  const stand = (x, y, z) => { player.pos.set(x + 0.5, y, z + 0.5); player.vel.set(0, 0, 0); player.ground = false; life.top = null; go(0.3); };
  // A ledge: three stone in a row, crouched walking off its end stays on it.
  for (let x = bx; x <= bx + 2; x++) put(x, by, bz, stone);
  // Left Ctrl a toggle: pressed and let go, crouched; pressed again, up.
  const ctrl = t => dispatchEvent(new KeyboardEvent(t, { code: 'ControlLeft', key: 'Control' }));
  fresh(); player.yaw = -Math.PI / 2; stand(bx, by + 1, bz); ctrl('keydown'); ctrl('keyup'); go(3, 'KeyW');
  if (!player.crouch) wrong.push('Left Ctrl turning crouch on');
  if (!(player.pos.x < bx + 3.35 && Math.abs(player.pos.y - (by + 1)) < 0.01) || !(player.eye < 1.35)) wrong.push('Left Ctrl keeping the player on a ledge: ' + player.pos.x.toFixed(2) + ' ' + player.pos.y.toFixed(2) + ' eyes ' + (player.eye || 0).toFixed(2));
  ctrl('keydown'); ctrl('keyup'); go(0.5);
  if (player.crouch || !(player.eye > 1.55)) wrong.push('Left Ctrl again standing up (' + player.eye.toFixed(2) + ')');
  // Running burns food only standing: Shift while crouched is no run.
  player.crouch = true; keys.clear(); keys.add('ShiftLeft'); player.vel.set(3, 0, 0);
  const foodWas = life.food; life.food = LIFE.food; lifeStep(1); const crouchDrain = LIFE.food - life.food;
  player.crouch = false; life.food = LIFE.food; player.vel.set(3, 0, 0); lifeStep(1); const runDrain = LIFE.food - life.food;
  keys.clear(); player.vel.set(0, 0, 0); life.food = foodWas;
  if (!(runDrain > crouchDrain)) wrong.push('running read only standing (' + runDrain.toFixed(3) + ', ' + crouchDrain.toFixed(3) + ')');
  // Falls: 8 blocks takes 5, 3 none.
  const fy = by - 20; for (let x = bx - 1; x <= bx + 1; x++) for (let z = bz - 1; z <= bz + 1; z++) put(x, fy, z, stone);
  fresh(); player.pos.set(bx + 0.5, fy + 9, bz + 0.5); player.vel.set(0, 0, 0); player.ground = false; go(2);
  const fell8 = lifeMost() - life.hp;
  fresh(); player.pos.set(bx + 0.5, fy + 4, bz + 0.5); player.vel.set(0, 0, 0); player.ground = false; go(1.5);
  if (fell8 !== 5 || life.hp !== lifeMost()) wrong.push('a fall of 8 taking 5 and one of 3 none: ' + fell8 + ' ' + life.hp);
  // Breath: under water 10 s then 1 a second.
  const wy = by - 40, water = blocks.byName.water.id; for (let k = 0; k < 3; k++) put(bx, wy + k, bz, water);
  fresh(); player.pos.set(bx + 0.5, wy, bz + 0.5); player.eye = 1.6; steps(9.9); const held10 = life.hp, air = life.breath; steps(2.2);
  if (held10 !== lifeMost() || !(air < 0.2) || life.hp !== lifeMost() - 2) wrong.push('breath under water: ' + held10 + ' ' + air.toFixed(2) + ' ' + life.hp);
  // Lava: 2 at once and 2 each half second.
  const ly = by - 50; put(bx, ly, bz, blocks.byName.lava.id); put(bx, ly + 1, bz, blocks.byName.lava.id);
  fresh(); player.pos.set(bx + 0.5, ly, bz + 0.5); lifeStep(1 / 30); const once = lifeMost() - life.hp; steps(0.55);
  if (once !== 2 || lifeMost() - life.hp !== 4) wrong.push('lava: ' + once + ' ' + life.hp);
  // Healing while fed, hunger draining, faster running, starving never below 1.
  player.pos.set(bx + 0.5, by + 30, bz + 0.5);
  fresh(); life.hp = 5; steps(8.2); const healed = life.hp, fed = life.food;
  if (healed !== 7 || !(fed < 19.1 && fed > 18.7)) wrong.push('healing while fed: ' + healed + ' ' + fed.toFixed(2));
  fresh(); life.hp = lifeMost(); steps(90); const idle = LIFE.food - life.food;
  fresh(); keys.add('ShiftLeft'); player.vel.set(6.5, 0, 0); steps(90); keys.clear(); player.vel.set(0, 0, 0); const ran = LIFE.food - life.food;
  if (!(Math.abs(idle - 1) < 0.05) || !(ran > idle * 3.5)) wrong.push('hunger draining, faster running: ' + idle.toFixed(2) + ' ' + ran.toFixed(2));
  fresh(); life.food = 0; life.hp = 3; steps(30);
  if (life.hp !== 1) wrong.push('starving never below 1: ' + life.hp);
  // At 0: back at the spawn, whole, the bag kept.
  fresh(); bag.push({ item: 'fish', by: 'you', at: 0 }); const bagged = bag.length; lifeHarm(99, 'test');
  const home = world.spawn(8, 8);
  if (life.hp !== lifeMost() || Math.hypot(player.pos.x - home.x, player.pos.z - home.z) > 0.01 || bag.length !== bagged || !hurtEdge.classList.contains('on')) wrong.push('back at the spawn at 0 with the bag kept: ' + life.hp + ' ' + bag.length);
  // The varied diet.
  fresh(); life.food = 0; const a = eat('fish'), b = eat('fish'), c = eat('fish'); eat('apple'); eat('bread'); const d = eat('carrot');
  life.t += LIFE.forget + 1; life.food = 0; const e = eat('fish');
  if (a !== 2 || !(Math.abs(b - 1.4) < 1e-9) || !(Math.abs(c - 0.8) < 1e-9) || d !== 4 || e !== 2) wrong.push('the varied diet: ' + [a, b, c, d, e].join(' '));
  // Eating from the hand, the next from the bag.
  fresh(); life.food = 5; bag.length = 0; bag.push({ item: 'fish', by: 'you', at: 0 }); handHold('fish');
  const ate1 = eatHeld(), still = itemOf(state.handItem) && itemOf(state.handItem).name, left = bag.length, ate2 = eatHeld();
  if (!ate1 || still !== 'fish' || left !== 0 || !ate2 || state.handItem != null || !(life.food > 7)) wrong.push('eating from the hand: ' + [ate1, still, left, ate2, state.handItem].join(' '));
  // Saved with the world and loaded back.
  fresh(); Object.assign(life, { hp: 6, food: 11.5, breath: 4.25, t: 321 }); eat('apple'); eat('bread');
  const kept = JSON.stringify(lifeSaved()), saved = JSON.parse(JSON.stringify(placer.save()));
  fresh(); placer.load(saved); const back = JSON.stringify(lifeSaved());
  if (back !== kept || !saved.life) wrong.push('health, breath, food and the diet saved with the world and loaded back: ' + kept + ' / ' + back);
  // Put back.
  for (const c of cells) world.set(...c, AIR, 'test');
  bag.length = 0; bag.push(...was.bag); state.handItem = was.hand; state.slot = was.slot; drawBars();
  player.pos.copy(was.pos); player.vel.set(0, 0, 0); player.yaw = was.yaw; player.pitch = was.pitch; player.eye = was.eye; physics.on = was.phys;
  keys.clear(); for (const k of was.keys) keys.add(k); if (was.cre != null) localStorage.setItem('placer.creative', was.cre);
  Object.assign(life, was.life); life.force = false; hurtEdge.classList.remove('on'); keepChunks(true);
  return wrong;
}
// Worn things: her stock points; the backpack on back_ riding her spine as it turns; boots on both feet; the ribbon and
// the fox pack on a fox; the fit holding her in a T pose and lying, an offset moving the pack, Confirm keeping it for
// the next time it is worn, Reset back to its fit.
function wearChecks() {
  const wrong = [], names = herBody.points().map(p => p.name).join(), back = herBody.points().find(p => p.name === 'back_');
  if (names !== 'back_,head_,tail_,foot_left_,foot_right_' || !back || back.bone !== 'spine' || back.at.join() !== '0,0.12,-0.14') wrong.push('her stock points: ' + names);
  const wornNow = () => (placer.worn('her') || []).map(w => w.key + '@' + w.point).join();
  if (!placer.wear('her', 'backpack') || wornNow() !== 'backpack@back_') wrong.push('the backpack on back_: ' + wornNow());
  const obj = herBody.wornObject('backpack'), at = () => { herBody.root.updateMatrixWorld(true); return obj.getWorldPosition(new THREE.Vector3()); };
  const gap = () => at().distanceTo(herBody.pointWorld('back_')), was = at(), gapWas = gap();
  herBody.turn('spine', 30, 0, 0); const bent = at(), gapBent = gap(); herBody.turn('spine', 0, 0, 0);
  if (bent.distanceTo(was) < 0.05 || Math.abs(gapBent - gapWas) > 1e-6) wrong.push('the pack riding her spine as it turns: ' + bent.distanceTo(was).toFixed(3));
  if (!placer.wear('her', 'boots') || !/boots:foot_left_@foot_left_,boots:foot_right_@foot_right_/.test(wornNow())) wrong.push('boots on both feet: ' + wornNow());
  if (!placer.wear('her', 'hat') || !placer.wear('her', 'ribbon') || placer.wear('her', 'nothing')) wrong.push('the hat and ribbon on, nothing made up');
  const fox = placer.creature('fox', player.pos.x + 3, player.pos.z + 3, 0, true);
  if (fox == null) wrong.push('a fox set down to wear the fox pack');
  else if (!placer.wear(fox, 'foxpack') || !placer.wear(fox, 'ribbon') || placer.worn(fox).map(w => w.key + '@' + w.point).join() !== 'foxpack@back_,ribbon@head_') wrong.push('the fox pack and a ribbon on a fox');
  if (fox != null) placer.creatureGone(fox);
  placer.fitHold('her', 'T pose'); herMove(0.05);
  if (Math.abs(herBody.angle('leftShoulder')[2] - 90) > 0.5 || Math.abs(herBody.angle('rightShoulder')[2] + 90) > 0.5 || !her.fit) wrong.push('the fit holding her in a T pose: ' + herBody.angle('leftShoulder').map(v => v.toFixed(0)));
  placer.fitHold('her', 'lie');
  if (Math.abs(herBody.base.rotation.x + Math.PI / 2) > 1e-3) wrong.push('the fit holding her lying');
  placer.fitHold('her', 'T pose');
  const before = at(); placer.wearOffset('her', 'backpack', [0, -0.1, 0], [0, 0, 0]);
  if (Math.abs(before.distanceTo(at()) - 0.1) > 1e-3) wrong.push('an offset moving the pack 0.1: ' + before.distanceTo(at()).toFixed(3));
  placer.fitConfirm('her');
  if (her.fit || herBody.base.rotation.x !== 0) wrong.push('Confirm letting her move again');
  placer.unwear('her', 'backpack'); placer.wear('her', 'backpack');
  const kept = placer.wearOffset('her', 'backpack');
  if (!kept || kept.at.join() !== '0,-0.1,0') wrong.push('the offset kept for the next time it is worn: ' + (kept && kept.at));
  if (placer.wearOffset('her', 'backpack', null).at.join() !== '0,0,0') wrong.push('Reset back to its fit');
  for (const k of ['backpack', 'boots', 'hat', 'ribbon']) placer.unwear('her', k);
  wornOwn.clear();
  if (wornNow()) wrong.push('all taken off: ' + wornNow());
  return wrong;
}
function bitMaterialChecks() {
  const wrong = [], stone = blocks.byName.stone, sm = materialId('stone'), pm = materialId('planks');
  if (!stone || !bitsOf(stone.id).some(v => v && v >>> 24 === sm)) wrong.push('stone cut into keeping stone');
  if (stone && colourFor(stone.id, 0, 0, 0) >>> 24 !== sm) wrong.push('a bit placed from stone keeping stone');
  const cx = Math.floor(player.pos.x), cy = Math.floor(player.pos.y) + 40, cz = Math.floor(player.pos.z), key = cx + ',' + cy + ',' + cz;
  if (world.get(cx, cy, cz) === AIR && !world.bits.has(key)) {
    world.setBit(cx, cy, cz, 0, 0, 0, withMaterial(0xabcdef, pm)); world.setBit(cx, cy, cz, 0, 0, 0, 0x00ff00);
    const v = world.bits.get(key)[0]; world.bits.delete(key); world.built.delete(key);
    if (v !== withMaterial(0x00ff00, pm)) wrong.push('painted keeping its material: ' + v.toString(16));
    // Material 200, its top bit set: kept whole through a cell and never negative.
    const hi = withMaterial(0x123456, 200);
    world.setBit(cx, cy, cz, 0, 0, 0, hi); const back = world.bits.get(key)[0]; world.bits.delete(key); world.built.delete(key);
    if (hi >>> 24 !== 200 || hi <= 0 || back !== hi || back >>> 24 !== 200) wrong.push('material 200 kept whole: ' + back);
  }
  const names200 = Array.from({ length: 200 }, (_, i) => (i === 199 ? 'planks' : 'no_such_block_' + i));
  const f200 = Uint32Array.from([withMaterial(0x123456, 200), withMaterial(0x654321, 199)]);
  materialsIn(f200, names200, knownMaterial);
  if (f200[0] >>> 24 !== pm || (f200[0] & 0xffffff) !== 0x123456 || f200[1] >>> 24 !== MATTER || f200[0] <= 0) wrong.push('material 200 in a file list mapped back: ' + [...f200].map(v => v.toString(16)));
  const f = Uint32Array.from([withMaterial(0xabcdef, 2), withMaterial(0x111111, 1), 0xff123456]);
  materialsIn(f, ['no_such_block', 'planks'], knownMaterial);
  if (f[0] >>> 24 !== pm || f[1] >>> 24 !== MATTER || f[2] !== 0xff123456 || (f[0] & 0xffffff) !== 0xabcdef) wrong.push('a file list mapped to this session: ' + [...f].map(v => v.toString(16)));
  const bp = bitsMaterials({ bits: [[0, 0, 0, 0, [withMaterial(5, 2), 0]]], materials: ['no_such_block', 'planks'] });
  if (bp.bits[0][4][0] >>> 24 !== pm || bp.bits[0][4][1] !== 0 || materialName(pm) !== 'planks') wrong.push('a blueprint read back');
  // A session holds 254 kinds cut into bits: the 254th keeps its place, the 255th reads matter and saves and loads so.
  const kindsHad = materialsSaved().length;
  for (let i = kindsHad; i < 253; i++) materialId('check_kind_' + i);
  const kindLast = materialId('check_kind_last'), kindOver = materialId('check_kind_over'), cutWorld = new World(world.seed, blocks), cutCell = '0,40,0';
  const cutGrid = new Uint32Array(BITS * BITS * BITS); cutGrid[0] = withMaterial(0x123456, kindLast); cutGrid[1] = withMaterial(0x654321, kindOver); cutWorld.bits.set(cutCell, cutGrid);
  const readWorld = new World(world.seed, blocks); readWorld.load(JSON.parse(JSON.stringify(cutWorld.save()))); const readGrid = readWorld.bits.get(cutCell);
  if (kindLast !== 254 || kindOver !== MATTER || !readGrid || readGrid[0] >>> 24 !== 254 || readGrid[1] >>> 24 !== MATTER || (readGrid[1] & 0xffffff) !== 0x654321) wrong.push('the 255th kind cut in a session: ' + kindLast + ' ' + kindOver + ' ' + (readGrid ? [readGrid[0] >>> 24, readGrid[1] >>> 24] : 'none'));
  materialsDrop(kindsHad);
  return wrong;
}
function wearingWindowChecks() {
  const wrong = [], bagKept = bag.slice(), packWas = state.backpack, keyOf = () => [...wornSlotsOf('you')].join(), E = wearing.ed, topWas = playerBody.colour('top');
  bag.length = 0; placer.give('backpack'); placer.give('hat');
  wearing.open('you');
  if (!wearing.shown() || document.querySelector('#wearw .tt').textContent !== 'WEARING' || document.getElementById('bagw').hidden || !document.querySelector('#wearw [data-a=model]') || document.querySelector('#wearw [data-at]')) wrong.push('WEARING and BAG opened on the player with no fit row');
  if (wearing.slotsShown().length !== 17 || document.querySelector('#wearw .wx .xh').textContent !== '6 slots' || !document.querySelector('#wearw .wt [data-a=model]')) wrong.push('eleven slots and the six Extras: ' + wearing.slotsShown().length);
  if (wearing.put('left:Head:0', 'backpack')) wrong.push('a pack refused on Head');
  if (!wearing.put('right:Back:0', 'backpack') || state.backpack !== 18 || bag.some(c => c.item === 'backpack') || !placer.worn('you').some(w => w.key === 'backpack')) wrong.push('the backpack put on Back from the bag, carrying 18');
  if (!wearing.put('left:Head:0', 'hat') || keyOf() !== 'right:Back:0,backpack,left:Head:0,hat') wrong.push('the hat on Head: ' + keyOf());
  wearing.tick(); wearing.render();
  if (!(document.querySelector('#wearw .wv canvas').width > 0)) wrong.push('the view drawn');
  wearing.select('right:Back:0'); wearing.edit();
  // The handles on for these checks, whatever the last opening kept; put back as it was before Close.
  const gimbalWas = E.gimbal(); E.gimbal(true);
  if (!E.shown() || !document.getElementById('wearw').hidden || !playerFit || playerFit.name !== 'T pose' || playerBody.root.parent === scene) wrong.push('Edit opening the editor on the player held in a T pose');
  if (E.title() !== 'backpack' || !E.gizmo() || E.place().join() !== '0.00,0.00,0.00' || !/^\d+ \u00d7 \d+ \u00d7 \d+$/.test(E.size())) wrong.push('the bag picked with its handles, Attach and size: ' + E.title() + ' ' + E.place() + ' ' + E.size());
  if (E.side('back') !== 'back' || E.side('front') !== 'front') wrong.push('the lit view button following the view');
  placer.wearOffset('you', 'backpack', [0, -0.1, 0], [0, 0, 0]); E.draw();
  if (E.place()[1] !== '-0.10') wrong.push('Attach following a move: ' + E.place());
  E.reset();
  if (placer.wearOffset('you', 'backpack').at.join() !== '0,0,0') wrong.push('Reset undoing the move');
  E.pose('sit');
  if (playerFit.name !== 'sit') wrong.push('a pose held');
  placer.wearOffset('you', 'backpack', [0, -0.1, 0], [0, 0, 0]);
  const P = E.painter(), i0 = P.bits.findIndex(v => v); P.bits[i0] = 0xff00ff00; P.remesh();
  if (!E.hide(true) || !E.hidden()) wrong.push('Hide others on the bag');
  const i1 = P.bits.findIndex(v => !v); P.bits[i1] = 0xff123456; P.remesh(); E.hide(false);
  E.confirm();
  if (E.shown() || wearing.shown() || playerFit || playerBody.root.parent !== scene || !wornOwn.has('you|backpack') || wornOwn.get('you|backpack').at[1] !== -0.1) wrong.push('Confirm keeping the move and going back to the world');
  if (!wornBitsOwn.has('you|backpack') || wornBitsOwn.get('you|backpack')[i0] !== 0xff00ff00 || wornBitsOwn.get('you|backpack')[i1] >>> 24 !== 255) wrong.push('the painted bag and its added matter kept on the player');
  // The hat picked like a part: a bit painted, a bit of matter added, moved and turned from head_, shown alone.
  wearing.open('you'); wearing.select('left:Head:0'); wearing.edit();
  if (E.title() !== 'hat' || !E.gizmo() || !E.hide(true) || !E.hidden()) wrong.push('the hat picked like a part and shown alone');
  const H = E.painter(), h0 = H.bits.findIndex(v => v), h1 = H.bits.findIndex(v => !v), hatMat = H.bits[h0] >>> 24;
  H.bits[h0] = ((H.bits[h0] & 0xff000000) | 0x0000ff) >>> 0; H.bits[h1] = 0xff654321; H.remesh();
  placer.wearOffset('you', 'hat', [0, 0.05, 0], [0, 15, 0]); E.reset();
  if (placer.wearOffset('you', 'hat').at.join() !== '0,0,0') wrong.push('Reset undoing the hat move');
  H.bits[h0] = ((H.bits[h0] & 0xff000000) | 0x0000ff) >>> 0; H.bits[h1] = 0xff654321; H.remesh();
  placer.wearOffset('you', 'hat', [0, 0.05, 0], [0, 15, 0]); E.confirm();
  const hatKept = () => { const g = wornBitsOwn.get('you|hat'), o = placer.wearOffset('you', 'hat'); return !!g && (g[h0] & 0xffffff) === 0x0000ff && g[h0] >>> 24 === hatMat && g[h1] >>> 24 === 255 && o.at[1] === 0.05 && o.turn[1] === 15; };
  if (!hatKept()) wrong.push('the hat edits and fit kept by Confirm, the added bit as matter');
  wearing.open('you'); wearing.model();
  if (!E.shown() || E.pickPart('upperTorso') !== 'upperTorso' || !E.gizmo() || !E.paintPart(0x00ff00) || playerBody.colour('top') !== '#00ff00') wrong.push('Model editor picking the upper torso and painting it');
  // The looks history: a paint a step, Reset a step, Undo bringing the paint back, Redo the reset again; a step older
  // than the set days is not kept, but the last always is.
  {
    E.settle(); const h = E.history(), was = playerBody.colour('top');
    E.paintPart(0xff0000); const painted = E.settle() && E.history().steps === h.steps + 1;
    E.reset(); const reset = E.settle() === false && E.history().steps === h.steps + 2 && playerBody.colour('top') !== '#ff0000';
    const back = E.undo() && playerBody.colour('top') === '#ff0000' && E.history().at === h.steps;
    const again = E.redo() && playerBody.colour('top') !== '#ff0000' && !E.redo();
    const list = E.history().list, t0 = list[0].t; list[0].t = Date.now() - (looksDays() + 1) * 86400000;
    const dropped = E.history().kept.steps.length === list.length - 1 && E.history().kept.at === list.length - 2; list[0].t = t0;
    if (!painted || !reset || !back || !again || !dropped) wrong.push('the looks history taking, undoing and keeping steps: ' + [painted, reset, back, again, dropped, was].join());
  }
  // No box round what is picked; the Gimbal key hides the handles and a part is still picked, kept for the next opening.
  const keyGimbal = document.querySelector('#wearEd .etools [data-a=giz]');
  if (E.boxes() !== 0 || !keyGimbal || E.gimbal(false) || E.gizmo() || E.pickPart('head') !== 'head' || E.gizmo() || keyGimbal.classList.contains('on') || localStorage.getItem('placer.gimbal') !== '0' || !E.gimbal(true) || !E.gizmo()) wrong.push('the Gimbal key hiding and showing the handles, with no box round the pick');
  // The key sits right of the Hand and works whatever the tool: Hand, Paint and Edit keep the handles while it is on.
  const handKey = document.querySelector('#wearEd .etools [data-tool=hand]').getBoundingClientRect(), gimbalAt = keyGimbal ? keyGimbal.getBoundingClientRect() : null;
  const toolGimbal = ['hand', 'paint', 'edit'].map(t => { E.tool(t); return E.gizmo() && document.querySelector('#wearEd .etools [data-tool=' + t + ']').classList.contains('on'); });
  if (!gimbalAt || gimbalAt.left < handKey.right || Math.abs(gimbalAt.top - handKey.top) > 1 || toolGimbal.includes(false)) wrong.push('the Gimbal key right of the Hand, on with every tool: ' + toolGimbal.join());
  E.tool('paint');
  // A part picked grows in bits: Edit adds out past its box, a drag lays a layer, Trim takes what floats, undo steps
  // back; the reach and the figure's limit hold, a colour key follows, the bits save; Close puts its box back.
  const armBoxes = () => playerBody.parts.get('rightUpperArm').children.filter(m => m.isMesh && m.userData.colour !== undefined).length;
  {
    const P = E.painter(), capWas = GROW.cap;
    E.pickPart('rightUpperArm');
    const g = E.grown(), stock = g ? g.total() : 0;
    const side = E.fitsSide();
    if (side[0] > 0 || side[1] > 0 || !side[2]) wrong.push('the side panel fitting its column with Grow in it: ' + side.join());
    if (!g || stock !== 20 || armBoxes() || E.size() !== '5 \u00d7 2 \u00d7 2' || !playerBody.solids.includes([...g.meshes.values()][0])) wrong.push('the arm picked as bits in place of its box: ' + stock + ' ' + E.size());
    else {
      E.tool('edit'); P.brush = 1;
      for (let i = 0; i < 40; i++) { P.keep(); P.use({ bit: [0, -5 - i, 0], out: [0, -1, 0] }, true); }
      const grew = !!g.get(0, -45, 0) && g.total() === stock + 40 && g.meshes.size >= 3 && E.size() === '45 \u00d7 2 \u00d7 2';
      P.step(P.undos, P.redos); const undone = !g.get(0, -45, 0) && !!g.get(0, -44, 0); P.step(P.redos, P.undos);
      P.keep(); P.lay({ start: [4, -20, -3], end: [8, -20, 1], out: [0, 1, 0], more: true });
      const laid = g.total() === stock + 65, trimmed = E.trim(), kept = g.total() === stock + 40 && !!g.get(0, -45, 0);
      if (!grew || !undone || !laid || trimmed !== 25 || !kept) wrong.push('Edit growing the arm 40 bits, undo, a laid layer and Trim taking only it: ' + [grew, undone, laid, trimmed, kept].join());
      const r = GROW.reach, reach = g.set(0, -5 - r, 0, 0xff112233) && !g.set(0, -6 - r, 0, 0xff112233); g.set(0, -5 - r, 0, 0); g.remesh();
      const before = g.total(); GROW.cap = g.limits.count + 3;
      for (let i = 0; i < 6; i++) { P.keep(); P.use({ bit: [-1, -5 - i, 0], out: [0, -1, 0] }, true); }
      const capped = g.total() === before + 3 && E.say() === 'Bit limit reached'; GROW.cap = capWas;
      if (!reach || !capped) wrong.push('the reach and the bit limit holding: ' + reach + ' ' + capped + ' ' + E.say());
      const topNow = playerBody.colour('top'), drawn = g.get(0, -30, 0); playerBody.tint({ top: '#123456' });
      const followed = (g.get(0, -1, 0) & 0xffffff) === parseInt(playerBody.colour('top').slice(1), 16) && g.get(0, -30, 0) === drawn; playerBody.tint({ top: topNow });
      if (!followed) wrong.push('a grown part\'s stock bits taking its colour key, its drawn bits kept');
      const one = (JSON.parse(JSON.stringify(wearingSaved())).parts.you || []).find(x => x[0] === 'rightUpperArm'), back = makeBody(STOCK_BODY), bg = back.grow('rightUpperArm', true);
      if (one) bg.load(one[1]);
      if (!one || bg.total() !== g.total() || bg.get(0, -45, 0) !== g.get(0, -45, 0)) wrong.push('a grown part saved and loaded bit for bit');
    }
    E.tool('paint');
  }
  // A press goes onto the thing edited: the worn hat takes it and the figure under it grows nothing; the picked head
  // takes it; the head behind the hat and the backpack behind the chest take none, and a click there picks the chest.
  {
    const P = E.painter(), C = E.canvas(), bits = () => P.bits.filter(v => v).length;
    const centre = obj => {
      P.cube.updateMatrixWorld(true);
      if (P.mesh.parent === obj) { P.mesh.geometry.computeBoundingBox(); return P.mesh.geometry.boundingBox.getCenter(new THREE.Vector3()).applyMatrix4(P.mesh.matrixWorld); }
      return new THREE.Box3().setFromObject(obj).getCenter(new THREE.Vector3());
    };
    const spot = obj => { const at = centre(obj).project(P.camera), r = C.getBoundingClientRect(); return [r.left + (at.x + 1) / 2 * r.width, r.top + (1 - at.y) / 2 * r.height]; };
    // Where a part shows: down from its centre, which its hat may cover, to the first spot a press reaches it.
    const shows = obj => { const [x, y] = spot(obj); for (let dy = 0; dy < 240; dy += 3) if (P.hit({ clientX: x, clientY: y + dy })) return [x, y + dy]; return [x, y]; };
    const press = (obj, b, at) => {
      const [x, y] = at || spot(obj);
      C.dispatchEvent(new MouseEvent('mousedown', { button: b, clientX: x, clientY: y, bubbles: true, cancelable: true }));
      window.dispatchEvent(new MouseEvent('mouseup', { button: b, clientX: x, clientY: y, bubbles: true, cancelable: true }));
    };
    E.gimbal(false); E.home(); E.tool('edit');
    E.pick('hat'); const hatWas = bits(), grownWas = playerBody.grown().join(), growOnHat = E.growShown(); press(playerBody.wornObject('hat'), 0);
    const onHat = bits() === hatWas - 1 && playerBody.grown().join() === grownWas;
    E.pickPart('head'); const head = E.grown(), headWas = head ? head.total() : 0; press(null, 2, shows(playerBody.parts.get('head')));
    const onHead = !!head && head.total() === headWas + 1;
    if (growOnHat || !E.growShown()) wrong.push('the Grow row only for a body part, not a worn piece: ' + growOnHat + ' ' + E.growShown());
    const viaHat = head ? head.total() : 0; press(playerBody.wornObject('hat'), 2);
    const notBehindHat = !!head && head.total() === viaHat;
    const packWas = Array.from(wornBitsOwn.get('you|backpack') || []).join();
    E.pick('backpack'); press(playerBody.wornObject('backpack'), 0);
    const notBehindChest = Array.from(wornBitsOwn.get('you|backpack') || []).join() === packWas && E.title() === 'upperTorso';
    if (!onHat || !onHead || !notBehindHat || !notBehindChest) wrong.push('a press going onto the thing edited and never through what is in front: ' + [onHat, onHead, notBehindHat, notBehindChest].join());
    E.pick(null); E.tool('paint');
  }
  // Bits grown under a foot are what it stands on.
  {
    const fb = makeBody(STOCK_BODY), low0 = lowestY(fb), fg = fb.grow('leftLowerLeg', true);
    for (let i = 0; i < 8; i++) fg.set(0, -8 - i, 0, 0xff222222);
    fg.remesh(); const low1 = lowestY(fb); fb.grow('leftLowerLeg', false);
    if (!(low1 < low0 - 0.45) || Math.abs(lowestY(fb) - low0) > 1e-6) wrong.push('a grown foot standing lower and its box back after: ' + low0 + ' ' + low1);
    const tb = makeBody(STOCK_BODY), tg = tb.grow('leftLowerLeg', true); tb.pose(bodyPose(0, 0, false, false, 0));
    for (let i = 0; i < 8; i++) tg.set(0, -8 - i, 0, 0xff222222);
    tg.remesh(); tb.root.position.set(0, 10 - legDrop(tb), 0); const lift = grownStand(tb, 10);
    if (!(lift > 0.45) || Math.abs(lowestY(tb) - 10) > 0.01) wrong.push('a figure standing on bits grown under its foot: ' + lift + ' ' + lowestY(tb));
  }
  E.gimbal(gimbalWas);
  E.cancel();
  if (playerBody.grown().length || armBoxes() !== 1) wrong.push('Close putting the grown arm back to its box');
  if (E.shown() || !wearing.shown() || playerBody.colour('top') !== topWas || playerFit) wrong.push('Close putting the colour back and WEARING again');
  const turnShown = () => [...document.querySelectorAll('#wearEd [data-t]')].map(i => i.value).join(' '), leanAt = () => playerBody.lean('rightShoulder').join();
  wearing.model();
  if (E.hide(true) !== false || E.hideSay() !== 'No part picked' || E.hidden() || document.querySelector('#wearEd [data-hide]').checked) wrong.push('Hide others with nothing picked saying so and staying off');
  E.pickPart('rightUpperArm');
  const armFill = E.fills(), drawnIn = name => { let on = false; playerBody.parts.get(name).traverse(m => { if (m.isMesh && playerBody.solids.includes(m) && m.layers.isEnabled(0)) on = true; }); return on; };
  if (!E.hide(true) || E.hidden() < 4 || Math.abs(E.fills() - armFill) > 0.02 || E.mineAt().some(v => Math.abs(v) > 0.02) || !drawnIn('rightUpperArm')) wrong.push('Hide others drawing only the arm, centred and never zoomed in: ' + E.hidden() + ' ' + armFill + ' ' + E.fills() + ' ' + E.mineAt());
  if (E.hide(false) || E.hidden() || E.fills() !== armFill || !drawnIn('upperTorso')) wrong.push('Hide others off drawing the whole figure again');
  // The view moved by hand, off the figure: the wheel brings it in, Hand's left drag pans, the right drag turns.
  {
    const C = E.canvas(), r = C.getBoundingClientRect(), x = r.left + 12, y = r.top + 12;
    const mouse = (type, b, dx) => (type === 'mousedown' ? C : window).dispatchEvent(new MouseEvent(type, { button: b, clientX: x + dx, clientY: y, bubbles: true, cancelable: true }));
    C.dispatchEvent(new WheelEvent('wheel', { deltaY: -100, clientX: x, clientY: y, bubbles: true, cancelable: true }));
    const nearer = E.fills();
    E.tool('hand'); mouse('mousedown', 0, 0); mouse('mousemove', 0, 60); mouse('mouseup', 0, 60);
    const panned = E.view().at[0], turnWas = E.view().turn;
    E.tool('paint'); mouse('mousedown', 2, 0); mouse('mousemove', 2, 60); mouse('mouseup', 2, 60);
    const turned = Math.abs(E.view().turn - turnWas);
    E.home();
    if (!(nearer > armFill) || !(panned > 0.05) || turned < 0.3 || E.fills() !== armFill) wrong.push('the wheel zooming, Hand panning and the right drag turning: ' + armFill + ' ' + nearer + ' ' + panned + ' ' + turned);
  }
  if (turnShown() !== '0\u00b0 0\u00b0 0\u00b0') wrong.push('a part at rest in the held pose reading 0: ' + turnShown());
  E.turnPart(2, 20);
  if (turnShown() !== '0\u00b0 0\u00b0 20\u00b0' || Math.round(playerBody.angle('rightShoulder')[2]) !== Math.round(fitPose('T pose').rightShoulder ? fitPose('T pose').rightShoulder[2] : 0)) wrong.push('a turned part reading its offset from the pose: ' + turnShown());
  E.confirm(); wearing.open('you');
  if (leanAt() !== '0,0,20') wrong.push('Confirm keeping the turn as its offset from the pose: ' + leanAt());
  const saved = JSON.parse(JSON.stringify(wearingSaved())); wearingLoad(null);
  if (placer.worn('you').length || state.backpack !== 0 || wornBitsOwn.size || playerBody.leans().length) wrong.push('all taken off by a load without');
  wearingLoad(saved);
  if (keyOf() !== 'right:Back:0,backpack,left:Head:0,hat' || state.backpack !== 18 || placer.wearOffset('you', 'backpack').at.join() !== '0,-0.1,0' || !wornBitsOwn.has('you|backpack') || leanAt() !== '0,0,20' || !hatKept()) wrong.push('saved and loaded on the same slots with its move, its paint and the arm turn: ' + keyOf() + ' ' + leanAt());
  wearing.open('you');
  if (!wearing.takeOff('right:Back:0') || !bag.some(c => c.item === 'backpack') || state.backpack !== 0) wrong.push('the pack taken off into the bag');
  wearing.takeOff('left:Head:0'); wearing.open(null);
  rowMenuOpen([['Change body and clothing', () => wearing.open('her')]]);
  const row = rowMenu.el.querySelector('button'); if (row) row.click();
  if (!wearing.shown() || document.querySelector('#wearw .tt').textContent !== 'BODY AND CLOTHING' || rowMenuShown()) wrong.push('the menu row opening BODY AND CLOTHING on her');
  if (!wearing.put('left:Head:0', 'hat') || !placer.worn('her').some(w => w.key === 'hat')) wrong.push('the hat on her Head');
  wearing.takeOff('left:Head:0'); wearing.open(null);
  // A fox: the same row opens its window and holds it still till shut; an enemy kind is never opened.
  const fox = placer.creature('fox', undefined, undefined, 0);
  if (fox != null) {
    wearing.open(fox); const still = creatureList.get(fox).held === true && wearing.shown() && document.querySelector('#wearw .tt').textContent === 'BODY AND CLOTHING';
    wearing.open(null); const free = creatureList.get(fox).held === false;
    creatureSides.fox = 'enemy'; const shut = !lookable(fox); delete creatureSides.fox;
    if (!still || !free || !shut || !lookable(fox)) wrong.push('body and clothing on a fox: ' + [still, free, shut].join(' '));
    placer.creatureGone(fox);
  } else wrong.push('a fox for its body and clothing');
  for (const k of [...wornOwn.keys()]) if (/^(you|her)\|/.test(k)) wornOwn.delete(k);
  wornBitsOwn.clear(); playerBody.lean('rightShoulder', [0, 0, 0]); wornSlotsOf('you').clear(); wornSlotsOf('her').clear(); state.backpack = packWas; bag.length = 0; bag.push(...bagKept); itemMenuDraw();
  return wrong;
}
function piecesChecks() {
  const wrong = [...pieceChecks()];
  const bp = placer.pieceSample('selftest_oven', true), kind = pieceKind(bp.name), bx = Math.floor(player.pos.x) + 4, bz = Math.floor(player.pos.z) + 4;
  let by = Math.floor(player.pos.y) + 30;
  const free = y => [[0, 0, 0], [0, 1, 0], [0, 1, 1], [0, 0, 1], [0, 2, 0], [0, 2, 1]].every(([dx, dy, dz]) => world.get(bx + dx, y + dy, bz + dz) === AIR && !world.bits.has([bx + dx, y + dy, bz + dz].join()));
  while (!free(by) && by < Math.floor(player.pos.y) + 90) by++;
  const has = (dy, dz) => world.bits.has([bx, by + dy, bz + dz].join()), run = (s, n) => { for (let i = 0; i < n; i++) simFrame(s); };
  const id = placer.piece(bp, bx, by, bz, 0); let rec = pieceList.get(id), brain = rec && rec.brain;
  if (!rec || rec.keys.length !== 3 || !has(1, 1) || world.get(bx, by + 1, bz) !== blocks.byName.oven.id || !brain) wrong.push('the oven set down as plain blocks with its record and graph');
  else {
    placer.interact(bx, by + 1, bz + 1, 'player'); run(0.05, 2);
    const swinging = !!rec.playing && !has(1, 1);
    run(0.1, 8);
    if (!swinging || rec.playing || !has(0, 1) || has(1, 1) || JSON.stringify(rec.pose) !== '{"door":[90,0,0]}' || brain.vars.get('open') !== true) wrong.push('Interact opening the door: ' + JSON.stringify(rec.pose) + (swinging ? '' : ', not lifted while it swung'));
    if (pieceOfCell(bx, by, bz + 1) !== rec || pieceOfCell(bx, by + 1, bz + 1)) wrong.push('the open door still part of the piece');
    placer.interact(bx, by + 1, bz, 'player'); run(0.1, 9);
    if (rec.playing || !has(1, 1) || has(0, 1) || JSON.stringify(rec.pose) !== '{"door":[0,0,0]}' || brain.vars.get('open') !== false) wrong.push('Interact shutting it again');
    // No collider: the door swings into a block, leaves it be and stands apart as its own object, kept through a save,
    // and shuts back as blocks; its clip marked Collider, the same swing refused.
    world.set(bx, by, bz + 1, blocks.byName.stone.id);
    if (!placer.piecePlay(id, 'open')) wrong.push('the door kept from a block without a collider');
    run(0.1, 9);
    if (rec.playing || !rec.standing || world.get(bx, by, bz + 1) !== blocks.byName.stone.id || has(1, 1) || pieceOfCell(bx, by, bz + 1)) wrong.push('the door open over a block, the block kept');
    placer.load(placer.save()); rec = pieceList.get(id); brain = rec && rec.brain;
    if (!rec || !rec.standing || world.get(bx, by, bz + 1) !== blocks.byName.stone.id) { wrong.push('a door standing apart saved and loaded'); return wrong; }
    placer.piecePlay(id, 'close'); run(0.1, 9);
    if (rec.standing || !has(1, 1) || world.get(bx, by, bz + 1) !== blocks.byName.stone.id) wrong.push('the standing door shut back as blocks');
    // Marked Collider: the swing into the stone stops, settles shut and tells it hit; with the way clear, a fox standing
    // where the door swings is pushed out of its way.
    const openClip = clipsOf(kind).find(c => c.name === 'open'); openClip.collider = true; rec.lastHit = null;
    const played = placer.piecePlay(id, 'open'); run(0.1, 9);
    if (!played || rec.playing || JSON.stringify(rec.pose) !== '{"door":[0,0,0]}' || !has(1, 1) || world.get(bx, by, bz + 1) !== blocks.byName.stone.id || !rec.lastHit)
      wrong.push('a Collider clip stopping at a block: ' + [played, JSON.stringify(rec.pose), JSON.stringify(rec.lastHit)]);
    world.set(bx, by, bz + 1, AIR);
    const fox = placer.creature('fox', bx + 0.5, bz + 1.5, 0, true), fw = fox != null && creatureList.get(fox).walker;
    if (fw) { fw.place(bx + 0.5, by, bz + 1.5, 0); placer.piecePlay(id, 'open'); run(0.05, 18); }
    if (!fw || rec.playing || JSON.stringify(rec.pose) !== '{"door":[90,0,0]}' || (Math.floor(fw.x) === bx && Math.floor(fw.z) === bz + 1)) wrong.push('a Collider swing pushing a fox aside: ' + (fw && [fw.x, fw.z]));
    if (fox != null) placer.creatureGone(fox);
    placer.piecePlay(id, 'close'); run(0.1, 9); delete openClip.collider;
    // A lock on the door: hits wear it and hold the door shut until it breaks, then a hit from behind swings it open and
    // one from under it lying open shuts it; mended it holds again.
    const behind = [bx + 0.5, by + 1.5, bz - 2], front = [bx + 0.5, by - 1, bz + 1.5];
    placer.lockJoint(id, 'door', 1); const lockHit = placer.hitJoint(id, 'door', behind, 1); run(0.1, 9);
    const lockHeld = lockHit && lockHit.did === 'lock held' && JSON.stringify(rec.pose) === '{"door":[0,0,0]}';
    const broke = placer.hitJoint(id, 'door', behind, 1), swung = placer.hitJoint(id, 'door', behind, 1); run(0.1, 9);
    const hitOpen = JSON.stringify(rec.pose) === '{"door":[90,0,0]}';
    placer.hitJoint(id, 'door', front, 1); run(0.1, 9);
    const hitShut = JSON.stringify(rec.pose) === '{"door":[0,0,0]}', mended = placer.repairLock(id, 'door', 5), lockNow = placer.lockOf(id, 'door');
    placer.lockJoint(id, 'door', null);
    if (!lockHeld || !broke || broke.did !== 'lock broken' || !swung || swung.did !== 'swung' || !hitOpen || !hitShut || mended !== 1 || !lockNow || lockNow.broken || lockNow.tough !== 2)
      wrong.push('a lock on the door held, broken and mended, hits swinging it: ' + JSON.stringify([lockHit, broke, swung, hitOpen, hitShut, mended, lockNow]));
    // Toughness by material: a planks door 1, a stone one 2, glass 0.6, a door of bits on a sand body 0.5.
    const doorOf = (body, door) => ({ cells: [[0, 0, 0, body, 0], [0, 1, 0, door, 0]], joints: [{ name: 'door', cells: [[0, 1, 0]] }] });
    const toughs = [lockTough(doorOf('stone', 'planks'), 'door'), lockTough(doorOf('planks', 'stone'), 'door'), lockTough(doorOf('stone', 'glass'), 'door'), lockTough({ cells: [[0, 0, 0, 'sand', 0]], joints: [{ name: 'door', cells: [[0, 1, 0]] }] }, 'door')];
    if (toughs.join() !== '1,2,0.6,0.5') wrong.push('lock toughness by material: ' + toughs);
    // An item in hand set on the stove top by a right click, used up from the hand, taken back into it, set again.
    const keepSlot = state.slot, potItem = ITEM + items.findIndex(it => it.kitchen && it.name === 'pot');
    state.slot = HAND; state.handItem = potItem;
    placer.use(bx, by + 1, bz, [0, 1, 0]); run(0.05, 2);
    const put = world.bits.has([bx, by + 2, bz].join()) && rec.items[0] === 'pot' && state.handItem == null && brain.vars.get('cooking') === true;
    placer.use(bx, by + 2, bz, [0, 1, 0]);
    const took = !world.bits.has([bx, by + 2, bz].join()) && !rec.items[0] && state.handItem === potItem;
    placer.use(bx, by + 1, bz, [0, 1, 0]);
    if (!put || !took || rec.items[0] !== 'pot' || state.handItem != null) wrong.push('a pot set on the stove top from the hand, taken back and set again: ' + [put, took]);
    if (placer.pieceItem(id, 0, 'pot')) wrong.push('a second pot on a taken spot');
    state.slot = keepSlot; state.handItem = null; drawBars();
    // A block in hand: a right click at the pot takes it into the bag, at the oven opens it; Shift+right click places
    // the block on the pot, the pot kept.
    const keepBar = state.bar, keepFirst = bars[0][0], bagPots = () => bag.filter(b => b.item === 'pot').length, pots = bagPots();
    const look = () => { camera.position.set(bx + 0.5, by + 3.6, bz + 0.5); camera.rotation.set(-Math.PI / 2, 0, 0, 'YXZ'); camera.updateMatrixWorld(); };
    state.bar = 0; state.slot = 0; bars[0][0] = blocks.byName.stone.id;
    look(); act(2);
    const bagged = !world.bits.has([bx, by + 2, bz].join()) && !rec.items[0] && bagPots() === pots + 1;
    look(); act(2); run(0.1, 9);
    const opened = JSON.stringify(rec.pose) === '{"door":[90,0,0]}';
    placer.interact(bx, by + 1, bz, 'player'); run(0.1, 9);
    placer.pieceItem(id, 0, 'pot'); look(); act(2, true);
    const placed = world.get(bx, by + 3, bz) === blocks.byName.stone.id && rec.items[0] === 'pot';
    placer.clear(bx, by + 3, bz);
    if (!bagged || !opened || !placed || rec.items[0] !== 'pot') wrong.push('a block in hand taking the pot into the bag, opening the oven, placed on the pot with Shift: ' + [bagged, opened, placed]);
    bars[0][0] = keepFirst; state.bar = keepBar; state.slot = keepSlot; drawBars();
    // The item menu: Shift+right click with an empty hand opens it with the shown parts only and nothing not exposed;
    // fish from the bag put inside and taken back; a taken slot refused; All blocks searched; exposed values; with the
    // Editor Connected; the slots through the graph's nodes.
    state.slot = HAND; state.handItem = null; look(); act(2, true);
    const mr = itemMenu.root, heads = () => mr ? [...mr.querySelectorAll('.ph b')].map(b => b.textContent).join(',') : '';
    const menuOpen = itemMenuShown() && itemMenu.id === id && heads() === 'Stove top,Inside' && !mr.querySelector('[data-xn],[data-jx]') && mr.querySelector('.tt').textContent === entLine(rec);
    bag.push({ item: 'fish', by: 'you', at: 0 }); const fishes = () => bag.filter(b => b.item === 'fish').length, fish0 = fishes();
    const inside = placer.itemMenuPut(2, 'fish', 'bag') && rec.items[2] === 'fish' && fishes() === fish0 - 1 && has(1, 1) && mr.querySelectorAll('.slot[draggable]').length === 2;
    const refused = !placer.itemMenuPut(0, 'kettle', 'all') && rec.items[0] === 'pot';
    const menuBack = placer.itemMenuTake(2) && !rec.items[2] && fishes() === fish0 && has(1, 1);
    // All blocks only in Creative; then searched.
    const creativeWas = isCreative(); setCreative('on', false); placer.itemMenuTab('all');
    const allHidden = itemMenu.tab === 'bag' && mr.querySelector('[data-tab="all"]').hidden && !placer.itemMenuPut(2, 'stone', 'all') && !rec.items[2];
    setCreative('on', true); placer.itemMenuTab('all', 'stone'); const found = allHidden && !mr.querySelector('[data-tab="all"]').hidden && /found$/.test(mr.querySelector('.ft').textContent) && mr.querySelectorAll('.g6 i.dim').length > 0;
    setCreative('on', creativeWas); placer.itemMenuTab('bag');
    // Shift+click: two fish as a stack go in as far as free slots take them (Inside only), and back out to the bag.
    bag.push({ item: 'fish', by: 'you', at: 0 }); itemMenuDraw();
    const fishCell = [...mr.querySelectorAll('[data-item="fish"]')].find(c => c.dataset.src === 'bag'), fishN = fishes();
    if (fishCell) fishCell.dispatchEvent(new MouseEvent('click', { bubbles: true, shiftKey: true }));
    const shiftIn = !!fishCell && rec.items[2] === 'fish' && fishes() === fishN - 1 && rec.items[0] === 'pot';
    const fishSlot = mr.querySelector('.slot[data-zone="2"][draggable]'); if (fishSlot) fishSlot.dispatchEvent(new MouseEvent('click', { bubbles: true, shiftKey: true }));
    const shiftOut = !!fishSlot && !rec.items[2] && fishes() === fishN;
    // Dragged out of the window: the fish stack lies ahead, waiting before it can be picked up.
    const outWas = lying.length, outN = itemMenuOut({ item: 'fish', src: 'bag', n: fishN }), outLaid = lying.slice(outWas).find(l => l.item === 'fish');
    const dropped = outN === fishN && fishes() === 0 && !!outLaid && outLaid.n === fishN && outLaid.wait > 0;
    if (outLaid) lyingGone(outLaid); for (let i = 0; i < fishN; i++) bag.push({ item: 'fish', by: 'you', at: 0 });
    // Stacks: 70 of a block as 64 and 6, 20 pots as 16 and 4.
    const bagKept = bag.slice(); bag.length = 0;
    for (let i = 0; i < 70; i++) bag.push({ item: 'stone', by: 'you', at: 0 }); for (let i = 0; i < 20; i++) bag.push({ item: 'pot', by: 'you', at: 0 });
    itemMenuDraw(); const stackRead = JSON.stringify(bagStacks().map(s => s.n)), cellsRead = [...mr.querySelectorAll('.g6 [data-src="bag"]')].map(c => c.dataset.n).join();
    bag.length = 0; bag.push(...bagKept); itemMenuDraw();
    if (!shiftIn || !shiftOut || !dropped || stackRead !== '[64,6,16,4]' || cellsRead !== '64,6,16,4' || mr.querySelector('.ft').textContent.indexOf(' / ') < 0)
      wrong.push('stacks in the item menu: ' + [shiftIn, shiftOut, dropped, stackRead, cellsRead]);
    // Storage grouped: Body (pockets with a jacket's), then Packs (a backpack, a potion bag, a toolbelt); 20 stacks of
    // stone fill the backpack then Body, a pot going to the toolbelt first, or after the stone with none worn.
    const storePackWas = state.backpack, storeHeads = () => [...mr.querySelectorAll('.sl .sh')].map(h => h.textContent).join();
    bag.length = 0; for (let i = 0; i < 20 * 64; i++) bag.push({ item: 'stone', by: 'you', at: 0 });
    state.backpack = 0; itemMenuDraw(); const storeBare = storeHeads();
    bag.push({ item: 'pot', by: 'you', at: 0 }); state.backpack = 18; clothes.set('Jacket', 4); carried.set('Potion bag', { size: 4, takes: 'Potions' }); itemMenuDraw(); const storeLoose = [...mr.querySelectorAll('.sl .g6')][0].children[2].dataset.item;
    carried.set('Toolbelt', { size: 4, takes: 'Tools' }); itemMenuDraw(); const storeGrouped = storeHeads(), storeFoot = mr.querySelector('.ft').textContent, storePacks = [...mr.querySelectorAll('.sl .g6')][1].children;
    const storeBelt = storePacks[22].dataset.item, storeKind = storePacks[18].className + ' ' + storePacks[18].dataset.tip;
    clothes.delete('Jacket'); carried.clear(); state.backpack = storePackWas; bag.length = 0; bag.push(...bagKept); itemMenuDraw();
    if (storeBare !== 'Body20 / 12' || storeGrouped !== 'Body2 / 16,Packs19 / 26' || storeFoot !== '21 / 42' || storeBelt !== 'pot' || storeLoose !== 'pot' || storeKind !== 'empty kind Potion bag, Potions')
      wrong.push('storage grouped: ' + [storeBare, storeGrouped, storeFoot, storeBelt, storeLoose, storeKind]);
    // Exposed: the Branch's If one toggle naming what a right click would do next, Open while shut and Close while
    // open; both Play animation clips each its own button; the door's Min and Max typed in, its limits changed.
    const nodesNow = brain.graph.pages[0].nodes, branch = nodesNow.find(n => n.id === 4), plays = nodesNow.filter(n => n.type === 'play');
    const xs = () => [...mr.querySelectorAll('[data-xn]')].map(b => b.textContent).join(','), xclick = q => { mr.querySelector(q).click(); run(0.1, 9); itemMenuDraw(); };
    branch.exp = ['kind']; itemMenuDraw(); const toggle0 = heads() === 'Stove top,Inside,Door' && xs() === 'Open';
    xclick('[data-xn]'); const doorOpen = toggle0 && JSON.stringify(rec.pose) === '{"door":[90,0,0]}' && brain.vars.get('open') === true && xs() === 'Close';
    xclick('[data-xn]'); const doorShut = JSON.stringify(rec.pose) === '{"door":[0,0,0]}' && brain.vars.get('open') === false && xs() === 'Open';
    delete branch.exp; for (const n of plays) n.exp = ['clip']; itemMenuDraw(); const both = xs() === 'Close,Open';
    xclick('[data-xn="' + plays.find(n => n.set.clip === 'open').id + '"]');
    const lit = mr.querySelector('[data-xn].on'), specific = both && JSON.stringify(rec.pose) === '{"door":[90,0,0]}' && !!lit && lit.textContent === 'Open';
    xclick('[data-xn="' + plays.find(n => n.set.clip === 'close').id + '"]');
    for (const n of plays) delete n.exp; rec.joints[0].exp = ['min', 'max']; itemMenuDraw();
    const ends = [...mr.querySelectorAll('[data-jx]')], ends0 = ends.map(x => x.value).join();
    if (ends[1]) { ends[1].value = '80'; ends[1].dispatchEvent(new Event('change', { bubbles: true })); }
    const minMax = ends0 === '0\u00b0,90\u00b0' && heads() === 'Stove top,Inside,Door' && rec.joints[0].limits[0].join() === '0,80';
    rec.joints[0].limits[0] = [0, 90]; delete rec.joints[0].exp; itemMenuDraw();
    // Its Door zone set to play open then close: found by a cell of it, used twice; then let be.
    const doorZone = rec.zones.findIndex(z => z.kind === 'use'), doorCell = pieceZoneCells(rec, doorZone)[0];
    rec.zones[doorZone].plays = 'open'; rec.zones[doorZone].then = 'close';
    const zoneFound = !!doorCell && pieceUseZone(rec, doorCell) === doorZone;
    zonePlays(rec, doorZone); run(0.1, 9); const playedOpen = JSON.stringify(rec.pose) === '{"door":[90,0,0]}';
    zonePlays(rec, doorZone); run(0.1, 9); const playedShut = JSON.stringify(rec.pose) === '{"door":[0,0,0]}';
    delete rec.zones[doorZone].plays; delete rec.zones[doorZone].then; delete rec.useNext;
    if (!zoneFound || !playedOpen || !playedShut || zoneReach(rec) !== ZONE_REACH) wrong.push('a Use zone playing open then close: ' + [zoneFound, playedOpen, playedShut, zoneReach(rec)]);
    // A clamp on this oven's door alone: Set joint angle held inside it on the nearest quarter, then let go and set open.
    placer.clampJoint(id, 'door', { limits: [[0, 45], [0, 0], [0, 0]] }); const doorClamp = placer.jointClamp(id, 'door');
    placer.setJoint(id, 'door', 'set', { angles: [90, 0, 0] }); run(0.1, 9); const heldShut = JSON.stringify(rec.pose) === '{"door":[0,0,0]}';
    placer.clampJoint(id, 'door', null); placer.setJoint(id, 'door', 'set', { angles: [90, 0, 0] }); run(0.1, 9); const setOpen = JSON.stringify(rec.pose) === '{"door":[90,0,0]}';
    placer.setJoint(id, 'door', 'set', { angles: [0, 0, 0] }); run(0.1, 9);
    if (!doorClamp || doorClamp.limits[0][1] !== 45 || !heldShut || !setOpen || JSON.stringify(rec.pose) !== '{"door":[0,0,0]}') wrong.push('a clamp on one piece holding Set joint angle: ' + [JSON.stringify(doorClamp), heldShut, setOpen]);
    placer.itemMenu(null); state.bar = 0; state.slot = 8; const keepTool = bars[0][8]; bars[0][8] = EDITOR; look(); act(2, false);
    const editor = itemMenuShown() && heads().includes('Connected') && !heads().includes('Door');
    placer.itemMenu(null); bars[0][8] = keepTool; state.bar = keepBar; state.slot = keepSlot; drawBars();
    const fake = (set, ins) => ({ host: pieceHost, self: id, set: k => set[k], in: k => (ins || {})[k], out() {}, seen() {} });
    NODES.slotput.run(fake({ slot: 'Inside' }, { item: 'fish' }));
    const read = NODES.slotitem.value(fake({ slot: 'Inside' }));
    const lyingWas = lying.length; let slotTook = ''; NODES.slottake.run(Object.assign(fake({ slot: 'Inside' }), { out(o) { slotTook = o.item; } }));
    const laid = lying.slice(lyingWas).find(l => l.item === 'fish'); if (laid) lyingGone(laid);
    rec.zones[2].slotKind = 'cook'; const kindRead = NODES.slotkind.value(fake({ slot: 'Inside' })) === 'cook' && NODES.slotkind.value(fake({ slot: 'Stove top' })) === 'plain'; delete rec.zones[2].slotKind;
    const nodes = read === 'fish' && slotTook === 'fish' && !!laid && kindRead && !rec.items[2] && !NODES.slotput.run(fake({ slot: 'Door' }, { item: 'fish' })) && !rec.items[1];
    // A hidden slot by name of one stack: food only, two fish in it and cooked fish refused, its kind read, what is
    // taken laid on the ground.
    rec.slots.push({ name: 'Pocket', size: 1, kind: 'Food', slotKind: 'cook' });
    const pocketIn = pieceHost.slotPut(id, 'Pocket', 'fish') && pieceHost.slotPut(id, 'Pocket', 'fish') && !pieceHost.slotPut(id, 'Pocket', 'fish_cooked') && !pieceHost.slotPut(id, 'Pocket', 'pot');
    const pocketRead = pieceHost.slotOf(id, 'Pocket') === 'fish' && pieceHost.slotKind(id, 'Pocket') === 'cook';
    const pocketWas = lying.length, pocketOut = pieceHost.slotTake(id, 'Pocket') === 'fish' && pieceHost.slotOf(id, 'Pocket') === 'fish';
    const pocketLaid = lying.slice(pocketWas).find(l => l.item === 'fish'); if (pocketLaid) lyingGone(pocketLaid);
    rec.slots.pop(); delete rec.held.Pocket;
    if (!pocketIn || !pocketRead || !pocketOut || !pocketLaid) wrong.push('a hidden slot of one stack taking food only, laid when taken: ' + [pocketIn, pocketRead, pocketOut, !!pocketLaid]);
    // An old Hidden Place zone made a slot under its zone name, its item inside, the zones after it renumbered.
    const old = { zones: [{ kind: 'use', cells: [] }, { kind: 'place', hidden: true, name: 'Pocket', takes: ['fish'], cells: [] }, { kind: 'place', cells: [] }], items: { 1: 'fish', 2: 'pot' }, standing: [{ zone: 2, rides: true }, { zone: 1, rides: true }] };
    slotsOf(old);
    if (JSON.stringify([old.slots, old.held, old.items, old.zones.length, old.standing]) !== '[[{"name":"Pocket","size":1,"type":"fish"}],{"Pocket":["fish"]},{"1":"pot"},2,[{"zone":1,"rides":true},{"rides":false}]]')
      wrong.push('an old Hidden Place zone made a slot: ' + JSON.stringify(old));
    for (let i = bag.length - 1; i >= 0 && fishes() > fish0 - 1; i--) if (bag[i].item === 'fish' && bag[i].at === 0) bag.splice(i, 1);
    if (!menuOpen || !inside || !refused || !menuBack || !found || !doorOpen || !doorShut || !specific || !minMax || !editor || itemMenuShown() || !nodes) wrong.push('the item menu: ' + [menuOpen, inside, refused, menuBack, found, doorOpen, doorShut, specific, minMax, editor, nodes] + ' ' + heads());
    if (!graphHost.interact([bx + 0.5, by + 1.5, bz + 2.4], 7) || (run(0.1, 9), JSON.stringify(rec.pose) !== '{"door":[90,0,0]}')) wrong.push('a creature using it through Interact with');
    const kept = placer.save(), n = (kept.pieces || []).length;
    placer.load(kept);
    const back = pieceList.get(id);
    if (!n || !back || JSON.stringify(back.pose) !== '{"door":[90,0,0]}' || pieceOfCell(bx, by, bz + 1) !== back || back.items[0] !== 'pot') wrong.push('pieces saved and loaded');
    placer.clear(bx, by + 1, bz);
    const gone = [[0, 0], [1, 0], [0, 1]].every(([dy, dz]) => world.get(bx, by + dy, bz + dz) === AIR && !has(dy, dz));
    if (!gone || pieceList.has(id)) wrong.push('broken whole');
    placer.undo();
    if (world.get(bx, by + 1, bz) !== blocks.byName.oven.id || !has(0, 1) || pieceList.has(id) || pieceOfCell(bx, by + 1, bz)) wrong.push('the undo bringing its blocks back as plain blocks');
  }
  // A pot on the top of the door rides it: lifted and drawn on the door mid-swing, in front when open, back the same.
  const x2 = bx + 3; let y2 = by;
  const free2 = y => [0, 1, 2].every(dy => [0, 1, 2].every(dz => world.get(x2, y + dy, bz + dz) === AIR && !world.bits.has([x2, y + dy, bz + dz].join())));
  while (!free2(y2) && y2 < by + 60) y2++;
  const rider = Object.assign(clone(bp), { zones: [{ kind: 'place', cells: [[0, 1, 1]], face: 0, facing: 0, takes: ['pot'] }] });
  const id2 = placer.piece(rider, x2, y2, bz, 0), rec2 = pieceList.get(id2), top = [x2, y2 + 2, bz + 1].join(), out = [x2, y2, bz + 2].join();
  if (!rec2 || !placer.pieceItem(id2, 0, 'pot') || !world.bits.has(top)) wrong.push('a pot set on the top of the door');
  else {
    const first = Array.from(world.bits.get(top));
    placer.piecePlay(id2, 'open'); run(0.05, 2);
    const lifted = !!rec2.playing && !world.bits.has(top) && rec2.playing.body.solids.length === 2;
    run(0.1, 8);
    if (!lifted || !world.bits.has(out) || world.bits.has(top)) wrong.push('the pot riding the door open: ' + (lifted ? '' : 'not lifted with it, ') + [...world.bits.keys()].filter(k => k.startsWith(x2 + ',')).join(' '));
    placer.piecePlay(id2, 'close'); run(0.1, 9);
    const back = world.bits.get(top);
    if (world.bits.has(out) || !back || back.some((v, i) => v !== first[i])) wrong.push('the pot back on the shut door as it was');
  }
  if (rec2) pieceForget(rec2);
  for (let dy = 0; dy < 3; dy++) for (let dz = 0; dz < 3; dz++) { world.fill(x2, y2 + dy, bz + dz, null); meshBits([x2, y2 + dy, bz + dz].join()); remesh(x2, y2 + dy, bz + dz); }
  // A bench with a sit zone: her body seated, its seat on the bench top, facing the zone's arrow, hips bent; up again.
  const bench = { name: 'selftest_bench', size: [2, 1, 1], cells: [[0, 0, 0, 'planks', 0], [1, 0, 0, 'planks', 0]], bits: [], joints: [], zones: [{ kind: 'sit', cells: [[0, 0, 0], [1, 0, 0]], face: 0, facing: 1 }] };
  const bid = placer.piece(bench, bx, by, bz - 4, 0), who = placer.creature('body', bx + 0.5, bz - 6, 0, true) ?? placer.creature('body', undefined, undefined, 0, true);
  if (bid == null || who == null || !placer.sitOn(who, bid, 0)) wrong.push('her body seated on a sit zone');
  else {
    const sat = creatureList.get(who).walker, sb = sat.body, seat = new THREE.Box3();
    sb.parts.get(sb.rootName).traverse(m => { if (m.isMesh && sb.solids.includes(m)) seat.expandByObject(m); });
    if (Math.abs(seat.min.y - (by + 1)) > 0.03 || Math.abs(sat.heading - Math.PI / 2) > 0.01 || Math.abs(sb.angle('leftHip')[0] + 90) > 1) wrong.push('seated: ' + [seat.min.y - by, sat.heading, sb.angle('leftHip')[0]].map(v => v.toFixed(2)).join(', '));
    if (!placer.sitOn(who, null) || creatureList.get(who).seat) wrong.push('up again from the seat');
  }
  if (who != null) placer.creatureGone(who);
  if (bid != null) placer.clear(bx, by, bz - 4);
  // Actions by animation name: a lie zone named "Lay, Sleep" seats her with one of her own sleep or lay clips at random,
  // one picked or forced by name, a forced clip of other bones giving her own of its word; Sit on, Act on, Get up.
  {
    const own = clipsOf('body'), lie = own.find(k => k.name === 'lie'), named = n => Object.assign(clone(lie), { name: n }), added = [named('sleep_1'), named('Sleep_2'), named('lay_1')];
    own.push(...added); clipLib.set('selftest_other', [Object.assign(clone(lie), { name: 'sleep_tail', keys: Object.assign({ tail1: [{ f: 0, v: [0, 20, 0] }] }, clone(lie.keys)) })]);
    const bed = { name: 'selftest_bed', size: [3, 1, 1], cells: [[0, 0, 0, 'planks', 0], [1, 0, 0, 'planks', 0], [2, 0, 0, 'planks', 0]], bits: [], joints: [], zones: [{ kind: 'lie', name: 'Lay, Sleep', cells: [[0, 0, 0], [1, 0, 0], [2, 0, 0]], face: 0, facing: 1 }] };
    const did = placer.piece(bed, bx, by, bz - 4, 0), sl = placer.creature('body', bx + 0.5, bz - 6, 0, true) ?? placer.creature('body', undefined, undefined, 0, true);
    const words = actionWord('Sleep_2') === 'sleep' && actionWord('lay') === 'lay' && zoneWords('Lay, Sleep').join() === 'lay,sleep' && zoneWords('Sit 1').join() === 'sit';
    if (!words) wrong.push('action words from clip and zone names');
    if (did == null || sl == null) wrong.push('a bed and her body for actions by name: ' + [did, sl, world.get(bx, by, bz - 4), world.get(bx + 1, by, bz - 4)].join());
    else {
      const at = r => placer.sitOn(sl, did, 0, { rand: () => r }), low = at(0), high = at(0.99), picked = placer.sitOn(sl, did, 0, { pick: 'sleep_2' }), forced = placer.sitOn(sl, did, 0, { force: 'LAY_1' });
      const misfit = placer.sitOn(sl, did, 0, { force: 'sleep_tail', rand: () => 0 }), fits = clipFits(clipLib.get('selftest_other')[0], creatureList.get(sl).walker.body.joints);
      if (low !== 'sleep_1' || high !== 'lay_1' || picked !== 'Sleep_2' || forced !== 'lay_1' || misfit !== 'sleep_1' || fits) wrong.push('a clip by its first word, at random, picked, forced and her own when the bones do not fit: ' + [low, high, picked, forced, misfit, fits].join());
      placer.sitOn(sl, null);
      const node = (type, sets) => { let done = null; NODES[type].run({ self: sl, host: graphHost, brain: { rand: () => 0 }, in: () => null, set: k => sets[k], out: o => { done = o.done; }, seen() {} }); return done; };
      const seatOf = () => creatureList.get(sl).seat, sat = node('siton', { animation: '', within: 16 }) === true && !!seatOf(), up = node('getup', {}) === true && !seatOf();
      const acted = node('acton', { action: 'Sleep', animation: '', within: 16 }) === true && seatOf().piece === did && /^sleep/i.test(seatOf().clip);
      const none = node('acton', { action: 'cuddle', animation: '', within: 16 }) === false, forcedNode = node('acton', { action: 'lay', animation: 'Sleep_2', within: 16 }) === true && seatOf().clip === 'Sleep_2';
      if (!sat || !up || !acted || !none || !forcedNode) wrong.push('the Sit on, Act on and Get up nodes: ' + [sat, up, acted, none, forcedNode].join());
      node('getup', {});
      // The Use card on the bed: lay a plain row, sleep a folder of random and its clips; each pick seats her so.
      const card = () => JSON.stringify(placer.useCard()), row = label => useCard.el && [...useCard.el.querySelectorAll('[data-label]')].find(b => b.dataset.label === label);
      const tap = label => { const b = row(label); if (b) b.click(); return !!b; }, opened = () => placer.interact(bx, by, bz - 4, 'player');
      opened(); const shut = card(), head = useCard.el && useCard.el.querySelector('.ph span') && useCard.el.querySelector('.ph span').textContent;
      tap('sleep 2'); const unfolded = card(), arrow = !!row('sleep 2') && row('sleep 2').classList.contains('open') && !!row('sleep 2').querySelector('i');
      tap('sleep/sleep_1'); const byClip = placer.useCard() === null && !!seatOf() && seatOf().piece === did && seatOf().clip === 'sleep_1';
      opened(); tap('lay'); const byWord = !!seatOf() && seatOf().clip === 'lay_1';
      opened(); tap('sleep 2'); tap('sleep/random'); const byChance = !!seatOf() && /^sleep_/i.test(seatOf().clip);
      if (shut !== '["lay","sleep 2"]' || head !== 'selftest_bed' || unfolded !== '["lay","sleep 2","sleep/random","sleep/sleep_1","sleep/Sleep_2"]' || !arrow || !byClip || !byWord || !byChance)
        wrong.push('the Use card\'s words on the bed: ' + [shut, head, unfolded, arrow, byClip, byWord, byChance].join(' '));
      useCardOpen(null); node('getup', {});
    }
    const tipped = document.querySelector('#anim [data-a=name]');
    if (!tipped || tipped.title !== 'random_wordOrNum will allow you to trigger many animations of random') wrong.push('the clip Name box tip');
    own.splice(own.length - added.length, added.length); clipLib.delete('selftest_other');
    if (sl != null) placer.creatureGone(sl);
    if (did != null) placer.clear(bx, by, bz - 4);
  }
  // The tools: its joints and zones read into the blueprint world and saved back the same, its O * and zones drawn.
  testing = true;
  try { localStorage.removeItem('placer.testFiles'); } catch (e) {}
  const keepWorld = placer.save(), keepAt = Object.assign({}, player.pos), keepTurn = [player.yaw, player.pitch];
  const tk = pieceKind('selftest_piece_bp'); pieceKnown(Object.assign(clone(bp), { name: 'selftest_piece_bp' })); clipSeeds.set(tk, clone(OVEN_CLIPS)); clipLib.delete(tk);
  placer.pieceEditor(Object.assign(clone(bp), { name: 'selftest_piece_bp' }));
  const kept = blueprintOf('selftest_piece_bp'), shape = b => JSON.stringify([b.joints.map(j => [j.name, j.at, j.cells]), b.zones.map(z => [z.kind, z.cells, z.face, z.facing])]);
  if (!bpWorld.on || !kept || shape(kept) !== shape(bp)) wrong.push('joints and zones kept through the blueprint world');
  const dk = maker.dock, dz = a => dk.querySelector('[data-a="' + a + '"]');
  if (dk.hidden || maker.on || pieceEdit.group.children.filter(o => o.isMesh).length !== bp.zones.length || (maker.jointsFigure() ? false : !pieceEdit.group.children.some(o => o.children && o.children.length))) wrong.push('the tools on in the dock, its O * and zones drawn');
  pieceEdit.tool = 'Use'; pieceBar(); maker.tab('zones'); const zoneShown = dz('zname').value === 'Door' && dz('zhide').textContent === 'Hidden' && !dz('zonePanel').hidden;
  dz('zhide').click(); const unhid = !bpWorld.zones[1].hidden && dz('zhide').textContent === 'Shown'; dz('zhide').click();
  if (!zoneShown || !unhid || !bpWorld.zones[1].hidden) wrong.push('a Use zone named and marked Shown or Hidden in the dock');
  // A Place zone's slot kind: Cook kept in the blueprint.
  pieceEdit.tool = 'Place'; pieceBar(); maker.tab('zones'); const cook = dk.querySelector('[data-a="zslot"][data-v="cook"]'); if (cook) cook.click();
  const placeZone = bpWorld.zones.find(z => z.kind === 'place');
  if (!cook || !placeZone || placeZone.slotKind !== 'cook' || dz('zslotRow').hidden || !dz('zhide').hidden) wrong.push('a Place zone set to cook, always shown: ' + JSON.stringify(placeZone));
  // The Slots tab: a slot made, sized, taking food, set to cook, kept in the blueprint, then removed.
  maker.tab('slots'); dz('add').click();
  const setSlot = (a, v) => { const x = dz(a); x.value = v; x.dispatchEvent(new Event('change', { bubbles: true })); };
  setSlot('ssize', '3'); setSlot('skind', 'Food'); const sCook = dk.querySelector('[data-a="sslot"][data-v="cook"]'); if (sCook) sCook.click();
  const slotKept = (blueprintOf('selftest_piece_bp').slots || [])[0], slotRows = dk.querySelectorAll('[data-a="list"] .lr').length;
  if (JSON.stringify(slotKept) !== '{"name":"Slot 1","size":3,"kind":"Food","slotKind":"cook"}' || slotRows !== 1 || dz('slotPanel').hidden || !dz('zonePanel').hidden)
    wrong.push('a hidden slot made in the Slots tab: ' + JSON.stringify(slotKept) + ' ' + slotRows);
  dz('sdrop').click(); if ((blueprintOf('selftest_piece_bp').slots || []).length || !dz('slotPanel').hidden) wrong.push('a hidden slot removed in the Slots tab');
  pieceEdit.tool = 'Use'; pieceBar(); maker.tab('zones');
  // The Zone panel: reach and Plays then set on the Door zone; the tabs list the parts, zones and joints.
  const reachIn = dz('zreach'); reachIn.value = '2'; reachIn.dispatchEvent(new Event('change', { bubbles: true }));
  const zplays = dz('zplays'); zplays.value = [...zplays.options].map(o => o.value).find(v => v) || ''; zplays.dispatchEvent(new Event('change', { bubbles: true }));
  if (!maker.jointsFigure()) wrong.push('the saved piece animated in the dock');
  else if (maker.st.clips.map(c => c.name).join() !== clipsOf(tk).map(c => c.name).join()) wrong.push('the dock and the game on different clips: ' + maker.st.clips.map(c => c.name) + ' / ' + clipsOf(tk).map(c => c.name));
  if (bpWorld.zones[1].reach !== 2 || !bpWorld.zones[1].plays) wrong.push('reach and Plays on a zone: ' + JSON.stringify(bpWorld.zones[1]));
  const listed = t => { maker.tab(t); return dk.querySelectorAll('[data-a="list"] .lr').length; };
  if (listed('parts') !== bp.joints.length || listed('zones') !== bp.zones.length || listed('joints') !== bp.joints.length) wrong.push('the Parts, Zones and Joints tabs');
  // The Joint panel: the joint made a hinge on Y, a stretch out to 8mc (half a cube), a top speed on X and its Max
  // exposed, kept in the blueprint.
  jointsHost.pick('joint', bp.joints[0].name); maker.tab('joints');
  dk.querySelector('[data-a="pjkind"][data-v="hinge"]').click(); dk.querySelector('[data-a="pjax"][data-v="1"]').click();
  const setIn = (a, i, v) => { const x = dk.querySelector('[data-a="' + a + '"][data-i="' + i + '"]'); x.value = v; x.dispatchEvent(new Event('change', { bubbles: true })); };
  setIn('pjst', 1, '8mc'); setIn('pjsp', 0, '2'); dk.querySelector('[data-a="pjexp"][data-v="max"]').click();
  const jk = blueprintOf('selftest_piece_bp').joints[0];
  if (!jk || jk.kind !== 'hinge' || jk.axis !== 1 || JSON.stringify(jk.exp) !== '["max"]' || JSON.stringify(jk.stretch) !== '[0,0.5]' || JSON.stringify(jk.speed) !== '[2,0,0]' || pieceSpec(jk && { size: bp.size, cells: [], bits: [], joints: [Object.assign({}, jk, { at: [0, 0, 0] })] }).joints[0].kind !== 'hinge')
    wrong.push('the Joint panel making a hinge on Y with a stretch, a speed and Max exposed: ' + JSON.stringify(jk));
  // The States tab: the piece's named states listed, one saved from the dock, its panel shown.
  const nStates = maker.st.poses.length; maker.tab('poses'); dk.querySelector('[data-a="add"]').click();
  if (listed('poses') !== nStates + 1 || dz('posePanel').hidden) wrong.push('a state saved on the States tab: ' + nStates + ' to ' + maker.st.poses.length);
  maker.tab('clips');
  leaveBlueprint(); pieceEditOn(false); clipLib.delete(tk); stateLib.delete(tk); clipSeeds.delete(tk); pieceKinds.delete(tk); placer.load(keepWorld); Object.assign(player.pos, keepAt); [player.yaw, player.pitch] = keepTurn;
  testing = false;
  for (const [dy, dz] of [[0, 0], [1, 0], [0, 1], [1, 1], [2, 0]]) { world.fill(bx, by + dy, bz + dz, null); meshBits([bx, by + dy, bz + dz].join()); remesh(bx, by + dy, bz + dz); }
  for (const r of [...pieceList.values()]) if (r.name === bp.name) pieceForget(r);
  for (let i = bag.length - 1; i >= 0; i--) if (bag[i].item === 'pot' || (bag[i].item === 'fish' && bag[i].by === 'you' && i === bag.length - 1)) bag.splice(i, 1);
  graphLib.delete(bp.name); clipLib.delete(kind); clipSeeds.delete(kind); pieceKinds.delete(kind);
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
  // The dock (1889 A): the Layers tab, a limb group folded and opened, the frames field, Frame on the bar, Snap as Hold.
  const dock = maker.dock, dq = a => dock.querySelector('[data-a="' + a + '"]');
  maker.tab('layers');
  if (dq('layerPanel').hidden || !dq('keyPanel').hidden || dock.querySelectorAll('[data-a="list"] .lr').length !== maker.st.clips.length) wrong.push('the Layers tab');
  if (maker.fold('Right arm', true).includes('rightElbow') || !maker.fold('Right arm', false).includes('rightElbow')) wrong.push('folding a limb group');
  maker.tab('clips');
  const framesIn = dq('frames'); framesIn.value = '9'; framesIn.dispatchEvent(new Event('change', { bubbles: true }));
  if (maker.st.clip.frames !== 9) wrong.push('the frames field');
  dq('frameIn').click();
  if (maker.st.clip.frames !== 10) wrong.push('Frame on the bar');
  dq('snap').click(); const snapHeld = !maker.st.opt.tween; dq('snap').click();
  if (!snapHeld || !maker.st.opt.tween) wrong.push('Snap as Hold');
  // Pass 2: Blank (F7) keys the standing pose, Copy and Paste carry a pose along, Mirror puts it on the other arm, a
  // clip mirrored, a mark, a preset eased onto a whole row and one kept.
  maker.pickJoint('rightElbow'); maker.frameAt(4); maker.keyDown('F7');
  const elbowAt = f => ((maker.st.clip.keys.rightElbow || []).find(k => k.f === f) || {}).v;
  if (!elbowAt(4) || elbowAt(4).some(v => v !== 0)) wrong.push('Blank on F7');
  maker.frameAt(0); dq('copy').click(); maker.frameAt(5); dq('paste').click();
  if (!elbowAt(5) || elbowAt(5).join() !== elbowAt(0).join()) wrong.push('Copy and Paste');
  dq('mirror').click();
  const leftAt5 = ((maker.st.clip.keys.leftElbow || []).find(k => k.f === 5) || {}).v;
  if (!leftAt5 || Math.abs(leftAt5[0] - elbowAt(0)[0]) > 1e-6 || Math.abs(leftAt5[1] + elbowAt(0)[1]) > 1e-6) wrong.push('Mirror onto the other arm');
  const clipsWere = maker.st.clips.length; dq('clipMirror').click();
  if (maker.st.clips.length !== clipsWere + 1 || maker.st.clip.name !== 'arm test mirrored' || !(maker.st.clip.keys.leftElbow || []).length) wrong.push('a clip mirrored');
  maker.clip('arm test');
  if (maker.marks([{ f: 2, name: 'step' }]).length !== 1 || maker.st.clip.marks[0].name !== 'step') wrong.push('a mark on the clip');
  maker.frameAt(6); maker.keyDown('F5'); if (maker.st.clip.marks[0].f !== 2) wrong.push('a mark kept before a frame put in after it');
  maker.frameAt(0); maker.keyDown('F5'); if (maker.st.clip.marks[0].f !== 3) wrong.push('a mark moved by a frame put in before it');
  maker.marks([]);
  maker.pickKey('rightElbow', 0); dq('same').click();
  dock.querySelector('[data-a="same"][data-v="row"]').click(); dock.querySelector('[data-a="preset"][data-v="0"]').click();
  if (!(maker.st.clip.keys.rightElbow || []).every(k => Array.isArray(k.curve) && k.curve[0] === 0.55)) wrong.push('a preset on the whole row');
  dock.querySelector('[data-a="same"][data-v="key"]').click(); dq('savePreset').click();
  if (maker.st.presets.length !== 1 || !dock.querySelector('[data-a="preset"][data-v="2"]')) wrong.push('a preset kept');
  maker.st.presets.length = 0;
  // The joint's preview: Limp weighted to 40, listed on the Overrides tab, Hidden takes its blocks away, Keyed lets it
  // go; a pose saved on the Poses tab, renamed, and keyed at the playhead.
  maker.pickJoint('leftElbow'); dock.querySelector('[data-a="prev"][data-v="limp"]').click();
  const elbowOver = () => maker.st.fig.anim.overrides.get('leftElbow');
  if (!elbowOver() || elbowOver().mode !== 'limp') wrong.push('Limp from the joint preview');
  dq('weighted').click(); const weightIn = dq('weight'); weightIn.value = '40'; weightIn.dispatchEvent(new Event('change', { bubbles: true }));
  if (!elbowOver() || Math.abs(elbowOver().w - 0.4) > 1e-6) wrong.push('Weighted to 40');
  maker.tab('overrides');
  if (dock.querySelectorAll('[data-a="list"] .lr').length !== 1 || !dq('jointPanel') || dq('jointPanel').hidden) wrong.push('the Overrides tab');
  maker.tab('clips'); dock.querySelector('[data-a="prev"][data-v="hidden"]').click();
  const elbowSeen = () => { const b = maker.st.fig.body; let seen = false; b.parts.get(b.joints.get('leftElbow').part).traverse(m => { if (m.isMesh && b.solids.includes(m) && m.visible) seen = true; }); return seen; };
  if (elbowSeen()) wrong.push('Hidden from the joint preview');
  dock.querySelector('[data-a="prev"][data-v="animated"]').click();
  if (elbowOver() || !elbowSeen()) wrong.push('Keyed back from the joint preview');
  maker.tab('poses'); dq('add').click();
  if (maker.st.poses.length !== 1 || dq('posePanel').hidden) wrong.push('a pose saved on the Poses tab');
  const poseNameIn = dq('poseName'); poseNameIn.value = 'reach'; poseNameIn.dispatchEvent(new Event('change', { bubbles: true }));
  maker.frameAt(7); dq('poseKey').click();
  if (maker.st.poses[0].name !== 'reach' || !(maker.st.clip.keys.rightElbow || []).some(k => k.f === 7)) wrong.push('a pose renamed and keyed');
  maker.st.poses.length = 0; maker.tab('clips');
  // The Layer panel: the Right arm chip takes the arm out and puts it back, Let go and Hold last; the Test row: Play
  // ticked off and on, From frame 1, Walk with her carrying her forward and back.
  maker.tab('layers');
  const armChip = [...dock.querySelectorAll('[data-a="chip"]')].find(b => b.textContent === 'Right arm');
  if (!armChip) wrong.push('the Right arm chip');
  else { armChip.click(); const out = !drives(maker.st.clip).includes('rightElbow'); [...dock.querySelectorAll('[data-a="chip"]')].find(b => b.textContent === 'Right arm').click(); if (!out || !drives(maker.st.clip).includes('rightElbow')) wrong.push('a joint chip out and back'); }
  dock.querySelector('[data-a="then"][data-v="go"]').click(); const letGo = maker.st.clip.then === 'go';
  dock.querySelector('[data-a="then"][data-v="hold"]').click();
  if (!letGo || maker.st.clip.then) wrong.push('Then Let go and Hold last');
  if (!goneBy({ kind: 'once', then: 'go', frames: 6, fps: 12 }, 0.6) || goneBy({ kind: 'once', frames: 6, fps: 12 }, 0.6)) wrong.push('a let go clip past its end');
  dq('playTicked').click(); const tickedOff = !maker.st.playTicked; dq('playTicked').click();
  if (!tickedOff || !maker.st.playTicked) wrong.push('Play ticked');
  maker.frameAt(4); dq('fromStart').click();
  if (maker.st.frame !== 0 || !maker.st.playing) wrong.push('From frame 1');
  const standAt = maker.st.fig.body.root.position.clone(); dq('walkWith').click(); maker.tick(0.5);
  const walked = maker.st.fig.body.root.position.distanceTo(standAt); dq('walkWith').click();
  if (walked < 0.3 * maker.st.fig.body.root.scale.x || maker.st.fig.body.root.position.distanceTo(standAt) > 1e-6) wrong.push('Walk with her: ' + walked.toFixed(2));
  maker.play(false); maker.tab('clips');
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
    blueprinting.open('selftest_guard'); blueprinting.watch(ids[5]); blueprinting.page('Patrol'); blueprinting.tab('more');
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
    // The capture log at the card's bottom below SETTINGS under its LOG bar, the bar folding it away and opening it, kept on the node.
    blueprinting.page('Patrol');
    const lastOf = () => (blueprinting.box(13) || {}).lastElementChild, logAt = lastOf();
    if (!logAt || !logAt.classList.contains('lgs') || !logAt.querySelector('[data-logrows]') || logAt.previousElementSibling.querySelector('.sh').firstChild.textContent !== 'SETTINGS') wrong.push('the capture log below SETTINGS');
    else {
      logAt.querySelector('[data-fold]').click();
      // Its triangle filled both ways: turned to point at LOG while folded, down while open.
      const logTri = () => { const cs = getComputedStyle(lastOf().querySelector('.lgbar svg')); return { fill: cs.fill, turned: cs.transform !== 'none' }; };
      const shut = !!box.logFolded && !!lastOf().querySelector('[data-logrows][hidden]') && lastOf().querySelector('.lgbar span').textContent === 'LOG' && !lastOf().querySelector('.lgbar.open'), shutTri = logTri();
      lastOf().querySelector('[data-fold]').click();
      const openTri = logTri();
      if (!shut || box.logFolded || lastOf().querySelector('[data-logrows][hidden]') || !lastOf().querySelector('.lgbar.open')) wrong.push('the log folded and opened by its LOG bar');
      if (shutTri.fill !== openTri.fill || shutTri.fill === 'none' || !shutTri.turned || openTri.turned) wrong.push('the LOG triangle filled, pointing at LOG folded and down open');
    }
    if (!document.getElementById('bpw').classList.contains('movable') || !document.querySelector('#bpw .wgrip')) wrong.push('the window moved and resized like the others');
    // The Nodes tab (1894): every node in its group, folded and counted; a group opened; a search; the tip; a drag onto the graph; the menu folding.
    const bq = s => document.querySelector('#bpw ' + s), bqa = s => [...document.querySelectorAll('#bpw ' + s)], at = (t, x, y) => new MouseEvent(t, { bubbles: true, button: 0, clientX: x, clientY: y });
    blueprinting.st.open.clear(); blueprinting.tab('nodes');
    const total = Number((bq('[data-a="scount"]').textContent.match(/^(\d+) nodes$/) || [])[1]);
    if (!(total > 40) || bqa('.ni').length || bqa('.tg').length < 8) wrong.push('the Nodes tab folded with every node counted (' + total + ')');
    bq('.tg[data-grp="Actions"] span').click();
    const acts = bqa('.ni').map(r => r.dataset.type);
    if (!acts.length || acts.some(t => NODES[t].group !== 'Actions') || Number(bq('.tg[data-grp="Actions"] b').textContent) !== acts.length) wrong.push('Actions opened with its count');
    const nfind = bq('[data-a="nfind"]'); nfind.value = 'wa'; nfind.dispatchEvent(new Event('input', { bubbles: true }));
    const found = bqa('.ni').map(r => NODES[r.dataset.type].title.toLowerCase());
    if (!found.length || found.some(t => !t.includes('wa')) || bq('[data-a="scount"]').textContent !== found.length + ' of ' + total + ' nodes') wrong.push('a search: ' + bq('[data-a="scount"]').textContent);
    nfind.value = ''; nfind.dispatchEvent(new Event('input', { bubbles: true }));
    const row = bq('.ni'), rr = row.getBoundingClientRect(), cvr = bq('[data-a="cv"]').getBoundingClientRect(), before = blueprinting.st.page.nodes.length;
    row.dispatchEvent(at('mouseover', rr.left + 5, rr.top + 5));
    if (bq('[data-a="ntip"]').hidden || !bq('[data-a="ntip"] .d')) wrong.push('the tip with its pins');
    row.dispatchEvent(at('mousedown', rr.left + 5, rr.top + 5)); dispatchEvent(at('mousemove', cvr.left + cvr.width / 2, cvr.top + cvr.height / 2)); dispatchEvent(at('mouseup', cvr.left + cvr.width / 2, cvr.top + cvr.height / 2));
    const added = blueprinting.st.page.nodes[blueprinting.st.page.nodes.length - 1];
    if (blueprinting.st.page.nodes.length !== before + 1 || added.type !== row.dataset.type) wrong.push('a node dragged from the tree onto the graph');
    else { blueprinting.st.page.nodes.pop(); blueprinting.draw(); }
    blueprinting.st.mopen.clear();
    bq('[data-a="cv"]').dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true, clientX: cvr.left + 40, clientY: cvr.top + 40 }));
    const folded = !bq('[data-a="menu"]').hidden && bqa('.menu .mg').length >= 8 && !bqa('.menu .mi').length;
    bq('.menu .mg[data-mg="Flow"] span').click();
    if (!folded || bqa('.menu .mi').length !== Number(bq('.menu .mg[data-mg="Flow"] b').textContent)) wrong.push('the right-click menu folding by group');
    bq('[data-a="menu"]').hidden = true;
    // Every box on one spacing scale on every page: a 28 px header holding its unnamed first pins, 24 px rows; the bar's X
    // a button as tall as Pause that closes the window.
    const spaced = [];
    for (const pg of blueprinting.st.graph.pages) {
      blueprinting.page(pg.name);
      for (const box of bqa('[data-a="nodes"] .nd')) {
        const nh = box.querySelector('.nh'), lone = [...box.querySelectorAll('.np .pr')].some(r => r.querySelectorAll('[data-pin]').length === 1 && r.querySelector('[data-n=""]'));
        const rowsOff = [...box.querySelectorAll('.pr, .ir, .sr, .sh')].filter(r => r.offsetHeight < 24 || (!r.querySelector('input, select, button, .chips') && r.offsetHeight !== 24));
        if (nh.offsetHeight !== 28 || lone || rowsOff.length) spaced.push(pg.name + ' ' + nh.textContent + (lone ? ' an unnamed pin alone on a row' : '') + (rowsOff.length ? ' ' + rowsOff.map(r => r.offsetHeight).join('/') : ''));
      }
    }
    if (spaced.length) wrong.push('every box on one spacing scale (' + spaced.slice(0, 4).join('; ') + ')');
    blueprinting.page(blueprinting.st.graph.pages[0].name);
    const xb = bq('.wt button.x'), pb = bq('.wt [data-a="pause"]');
    if (!xb || !pb || xb.offsetHeight !== pb.offsetHeight || getComputedStyle(xb).borderTopWidth !== getComputedStyle(pb).borderTopWidth) wrong.push('the bar X a button like Pause');
    // E from inside Blueprints: the character screen over it, E again back to Blueprints; a text field keeps the key.
    if (document.activeElement && document.activeElement.blur) document.activeElement.blur();
    const iKey = t => t.dispatchEvent(new KeyboardEvent('keydown', { code: 'KeyE', key: 'e', bubbles: true }));
    iKey(bq('[data-a="cv"]'));
    const overBp = wearing.shown() && blueprinting.on;
    iKey(bq('[data-a="cv"]'));
    nfind.focus(); iKey(nfind); const typed = wearing.shown(); nfind.blur();
    if (!overBp || typed || wearing.shown() || !blueprinting.on || lockedEl()) wrong.push('E opening the character screen over it and shutting back to it (' + overBp + ', ' + typed + ')');
    dispatchEvent(new KeyboardEvent('keydown', { code: 'Escape', key: 'Escape' }));
    if (blueprinting.on || !document.getElementById('bpw').hidden) wrong.push('Esc closing it');
    blueprinting.open(); bq('.wt button.x').click();
    if (blueprinting.on || !document.getElementById('bpw').hidden) wrong.push('its X closing it');
  }
  for (const id of ids) placer.creatureGone(id);
  graphLib.delete('selftest_guard');
  testing = false;
  return wrong;
}
// Clamps on creatures: one fox's own, its kind's for the rest and any made after, its own let go back to its kind's,
// a Set joint angle held inside it, and the kind's kept with the world.
function jointClampChecks() {
  const wrong = [], ids = [0, 1].map(i => placer.creature('fox', player.pos.x + 3 + i * 1.5, player.pos.z + 4, 0, true)).filter(id => id != null);
  if (ids.length < 2) return ['two foxes for the clamp checks'];
  const bodyOf = id => creatureList.get(id).walker.body;
  placer.clampJoint(ids[0], 'neck', { limits: [[-10, 10], [-10, 10], [-5, 5]] });
  if (JSON.stringify(bodyOf(ids[0]).turn('neck', 30, 30, 30)) !== '[10,10,5]' || bodyOf(ids[1]).turn('neck', 30, 30, 30)[0] !== 30) wrong.push('one fox clamped and not the other');
  placer.clampJoint(ids[1], 'neck', { limits: [[0, 0], [0, 0], [0, 0]], speed: [2, 2, 2] }, true);
  const third = placer.creature('fox', player.pos.x + 6, player.pos.z + 4, 0, true);
  if (bodyOf(ids[0]).turn('neck', 30, 0, 0)[0] !== 10 || bodyOf(ids[1]).turn('neck', 30, 0, 0)[0] !== 0 || third == null || bodyOf(third).turn('neck', 30, 0, 0)[0] !== 0
    || JSON.stringify(placer.jointClamp(ids[1], 'neck').speed) !== '[2,2,2]') wrong.push('all of a kind clamped, one fox keeping its own, one made after taking it');
  placer.clampJoint(ids[0], 'neck', null);
  if (bodyOf(ids[0]).turn('neck', 30, 0, 0)[0] !== 0) wrong.push('its own clamp let go back to its kind');
  const saved = placer.save().clamps || [];
  if (!saved.some(([k]) => k === 'fox/neck')) wrong.push('the kind clamp kept with the world');
  if (placer.clampJoint(ids[0], 'no such joint', { limits: [[0, 0], [0, 0], [0, 0]] })) wrong.push('a clamp on a joint it has not');
  placer.clampJoint(ids[1], 'neck', null, true);
  // A hit on a fox's free neck swings it; a lock takes the hits until it breaks and the neck hangs limp; mended, it is
  // back on its clips.
  const fox = creatureList.get(ids[0]), from = [fox.walker.x + 2, fox.walker.y + 0.5, fox.walker.z];
  const before = fox.walker.body.angle('neck').join(); placer.hitJoint(ids[0], 'neck', from, 1); for (let i = 0; i < 3; i++) { fox.anim.step(0.05); fox.anim.apply(); }
  const swung = fox.walker.body.angle('neck').join() !== before;
  placer.lockJoint(ids[0], 'neck', 1); const broke = placer.hitJoint(ids[0], 'neck', from, 1), hangs = fox.anim.overrides.get('neck');
  placer.repairLock(ids[0], 'neck', 1); for (let i = 0; i < 12; i++) fox.anim.step(0.05);
  if (!swung || !broke || broke.did !== 'lock broken' || !hangs || hangs.mode !== 'limp' || hangs.strength !== 0 || fox.anim.overrides.has('neck') || placer.lockOf(ids[0], 'neck').broken)
    wrong.push('a fox neck hit, locked, broken and mended');
  for (const id of ids.concat(third == null ? [] : [third])) placer.creatureGone(id);
  if (kindClamps.size) { kindClamps.clear(); wrong.push('the kind clamp not let go'); }
  return wrong;
}
// Creative off: Q keeps Block, Z undoes nothing, a drag stays one cell; on with Fills and the wand in hand, Q steps
// the fills; the switch and its parts at the foot of the Tab window's side column, kept, the parts greyed while off.
function creativeChecks() {
  const wrong = [], was = placer.creative(), hand = [state.slot, state.handItem], key = code => { dispatchEvent(new KeyboardEvent('keydown', { code })); dispatchEvent(new KeyboardEvent('keyup', { code })); };
  const qRun = () => { const seen = []; for (let i = 0; i < 3; i++) { key('KeyQ'); seen.push(state.mode); } return seen.join(','); };
  placer.creative('on', false);
  if (qRun() !== 'block,block,block') wrong.push('Q stepped the fills with Creative off');
  const cx = 470, cy = 150, cz = 470;
  placer.place(cx, cy, cz, 'planks', 'test'); const before = undos.length; key('KeyZ');
  if (undos.length !== before || world.get(cx, cy, cz) !== blocks.byName.planks.id) wrong.push('Z undid with Creative off');
  placer.creative('on', true); placer.creative('undo', true); key('KeyZ');
  if (world.get(cx, cy, cz) === blocks.byName.planks.id) wrong.push('Z undid nothing with Creative and Undo on');
  placer.creative('fills', true);
  if (qRun() !== 'block,block,block') wrong.push('Q stepped the fills with a block in hand');
  state.slot = HAND; state.handItem = ITEM + items.findIndex(it => it.name === 'wand');
  if (qRun() !== 'flat,down,block') wrong.push('Q with the wand and Fills: ' + qRun());
  if (localStorage.getItem('placer.creative') !== '1') wrong.push('Creative not kept where survival reads it');
  // The Creative switch and its parts sit on the Saves side only, never in All blocks' folders.
  const tabWas = state.tab;
  state.tab = 'all'; openBlocks(true);
  if (document.querySelector('#folders #creative')) wrong.push('the Creative switch in All blocks');
  state.tab = 'saves'; openBlocks(true);
  const rows = [...document.querySelectorAll('#saveKinds #creative .cr')].map(r => r.dataset.part + (r.classList.contains('off') ? '-' : '') + (r.querySelector('.sw.on') ? '+' : ''));
  if (rows.length !== 4 || rows[0] !== 'on+') wrong.push('the switch and its parts in the Saves side: ' + rows.join(' '));
  placer.creative('on', false);
  if ([...document.querySelectorAll('#creative .cr')].filter(r => r.classList.contains('off')).length !== 3) wrong.push('the parts not greyed with Creative off');
  if (qRun() !== 'block,block,block' || document.querySelector('#mode span[data-mode="flat"]').hidden !== true) wrong.push('the Q box kept the fills with Creative off');
  openBlocks(false); state.tab = tabWas; placer.clear(cx, cy, cz, 'test');
  state.slot = hand[0]; state.handItem = hand[1];
  for (const part of ['undo', 'zoop', 'fills']) placer.creative(part, was[part]);
  placer.creative('on', was.on); placer.mode('block'); drawBars();
  return wrong;
}
// The self-test's time kept, and a throw anywhere in it reported with where it was, not lost.
window.placerSpawnTest = () => { const w = spawnChecks(); return w.length ? 'SPAWNTEST FAIL ' + w.join(', ') : 'SPAWNTEST PASS ' + JSON.stringify(spawnChecks.seen); };
window.placerSelfTest = () => { const t0 = performance.now(), spawnWas = spawner.on(); spawner.clear(); spawner.on(false); try { return selfTest(); } catch (e) { return 'SELFTEST FAIL threw: ' + e.message + ' at ' + String(e.stack || '').split(String.fromCharCode(10)).slice(0, 4).join(' / '); } finally { spawner.on(spawnWas); fall.hold = waterSim.hold = fall.quiet = life.hold = life.force = false; fall.testMs = Math.round(performance.now() - t0); } };
if (params.has('selftest')) setTimeout(() => console.log(selfTest()), 600);
