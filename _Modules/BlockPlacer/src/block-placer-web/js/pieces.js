// Jointed pieces and painted zones (chapter 60, pictured _Check/1853, 1854): a blueprint given O * joints as a figure's
// body is, its body the anchor and the cells past each joint its parts; zones painted on its faces (sit, lie, place,
// use) move with the part they are on. At rest its cells are plain blocks; the world side lives in main.js.
import * as THREE from './shared/three.module.min.js';
import { makeBody } from './figure.js';
import { TURNS, FACES } from './mesher.js';

export const ZONE_KINDS = ['sit', 'lie', 'place', 'use'];
export const ZONE_COLOURS = { sit: '#50d25a', lie: '#4682ff', place: '#ffa01e', use: '#eb4646' };
// A zone's name in its piece's menu and in Blueprinting: its own, else its kind and number.
export const zoneName = (zn, i) => (zn && zn.name) || (zn ? zn.kind[0].toUpperCase() + zn.kind.slice(1) + ' ' + (i + 1) : '');
// A zone's facing: where its arrow points, 0 to 3 as a block's front, +z, +x, -z, -x.
export const AHEAD = [[0, 0, 1], [1, 0, 0], [0, 0, -1], [-1, 0, 0]];
const OPEN = [[-180, 180], [-180, 180], [-180, 180]];
const key = c => c[0] + ',' + c[1] + ',' + c[2];
const near = (a, b) => a.every((v, i) => Math.abs(v - b[i]) < 1e-6);

// Which part a cell is in: the joint listing it, else the body.
export function partOf(bp) {
  const of = new Map();
  for (const j of bp.joints || []) for (const c of j.cells || []) of.set(key(c), j.name);
  return c => of.get(key(c)) || 'body';
}
export const anchorOf = bp => [bp.size[0] / 2, 0, bp.size[2] / 2];
const atOf = (bp, name) => (name === 'body' ? anchorOf(bp) : (bp.joints.find(j => j.name === name) || {}).at || anchorOf(bp));
// Joints in an order where each comes after the one it hangs from; one hanging from nothing known hangs from the body.
function ordered(bp) {
  const list = (bp.joints || []).filter(j => j && j.name && j.name !== 'body' && Array.isArray(j.at)), out = [], done = new Set(['body']);
  for (let pass = 0; pass < list.length + 1 && out.length < list.length; pass++)
    for (const j of list) if (!done.has(j.name) && (done.has(j.from || 'body') || !list.some(k => k.name === j.from))) { out.push(j); done.add(j.name); }
  return out;
}

// The piece as a figure's body: the root its body (its anchor the middle of its floor), each joint an O * with the
// cells past it as its part. meshes(cells, bits, part) gives meshes in the blueprint's own measure; none, a skeleton.
export function pieceSpec(bp, meshes) {
  const part = partOf(bp), a = anchorOf(bp);
  const sub = name => (meshes ? meshes(bp.cells.filter(c => part(c) === name), bp.bits.filter(c => part(c) === name), name) : []);
  const shift = (list, at) => { for (const m of list) m.position.set(m.position.x - at[0], m.position.y - at[1], m.position.z - at[2]); return list; };
  const joints = ordered(bp).map(j => {
    const from = bp.joints.some(k => k.name === j.from) ? j.from : 'body', fa = atOf(bp, from), cells = j.cells || [];
    const tip = cells.length ? [0, 1, 2].map(i => cells.reduce((s, c) => s + c[i] + 0.5, 0) / cells.length - j.at[i]) : [0, -0.5, 0];
    return { name: j.name, from, at: j.at.map((v, i) => v - fa[i]), limits: j.limits || OPEN, kind: j.kind, axis: j.axis, stretch: j.stretch, speed: j.speed, limb: '#ffa01e', part: { name: j.name, boxes: [], meshes: shift(sub(j.name), j.at), tip } };
  });
  return { wireSize: 0.05, root: { name: 'body', at: a, boxes: [], meshes: shift(sub('body'), a) }, joints };
}

// Turns as one of the 24 ways a block lies: the way whose x and y go where these two do, each snapped to its axis.
const snapAxis = v => { const i = [0, 1, 2].reduce((b, k) => (Math.abs(v[k]) > Math.abs(v[b]) ? k : b), 0); const o = [0, 0, 0]; o[i] = Math.sign(v[i]) || 1; return o; };
export function wayOf(x, y) {
  const sx = snapAxis(x), sy = snapAxis(y);
  const w = TURNS.findIndex(t => near(t([1, 0, 0]), sx) && near(t([0, 1, 0]), sy));
  return w < 0 ? 0 : w;
}
// A block lying way f, then turned way w with its part: the way it lies now.
export const compose = (w, f) => wayOf(TURNS[w](TURNS[f]([1, 0, 0])), TURNS[w](TURNS[f]([0, 1, 0])));
// A pose with every turn on the nearest quarter, as its cells can only lie.
export const snapPose = pose => Object.fromEntries(Object.entries(pose || {}).map(([n, v]) => [n, v.map(d => Math.round(d / 90) * 90)]));

function skeleton(bp, pose) {
  const body = makeBody(pieceSpec(bp, null));
  for (const [n, v] of Object.entries(pose || {})) body.turn(n, v[0], v[1], v[2]);
  body.root.updateMatrixWorld(true);
  return body;
}
const pivotOf = (body, name) => (name === 'body' ? body.base : body.joints.get(name).pivot);
// A point of the blueprint (in its own measure, at rest) on its part, posed.
function posedPoint(bp, body, name, p) { const at = atOf(bp, name); return pivotOf(body, name).localToWorld(new THREE.Vector3(p[0] - at[0], p[1] - at[1], p[2] - at[2])); }
const turnOf = (body, name) => pivotOf(body, name).getWorldQuaternion(new THREE.Quaternion());

// Where every cell lies with the joints turned (degrees, snapped to quarters): its spot at rest, its spot now, the way
// its part turned (0 none), its part; bits cells marked.
export function posedCells(bp, pose, exact) {
  const body = skeleton(bp, exact ? pose : snapPose(pose)), part = partOf(bp), out = [], ways = new Map();
  const wayFor = name => { if (!ways.has(name)) { const q = turnOf(body, name); ways.set(name, wayOf(new THREE.Vector3(1, 0, 0).applyQuaternion(q).toArray(), new THREE.Vector3(0, 1, 0).applyQuaternion(q).toArray())); } return ways.get(name); };
  const one = (c, bits) => {
    const name = part(c), p = posedPoint(bp, body, name, [c[0] + 0.5, c[1] + 0.5, c[2] + 0.5]);
    out.push({ from: [c[0], c[1], c[2]], to: [Math.round(p.x - 0.5), Math.round(p.y - 0.5), Math.round(p.z - 0.5)], way: wayFor(name), part: name, bits });
  };
  for (const c of bp.cells) one(c, false);
  for (const c of bp.bits) one(c, true);
  return out;
}

// A zone: where its painted faces' middle is, which way the face looks, where its arrow points, its part; posed.
export function zoneSpot(bp, zone, pose) {
  const body = skeleton(bp, pose || {}), part = partOf(bp), name = part(zone.cells[0] || [0, 0, 0]), F = FACES[zone.face || 0];
  const mid = [0, 1, 2].map(i => zone.cells.reduce((s, c) => s + c[i] + 0.5 + F.d[i] * 0.5, 0) / Math.max(1, zone.cells.length));
  const q = turnOf(body, name), at = posedPoint(bp, body, name, mid);
  const normal = new THREE.Vector3(...F.d).applyQuaternion(q), ahead = new THREE.Vector3(...AHEAD[zone.facing || 0]).applyQuaternion(q);
  const round = v => v.toArray().map(n => Math.round(n * 1000) / 1000);
  return { at: round(at), normal: round(normal), ahead: round(ahead), part: name };
}
// The cell an item put on a place zone goes in: the one its face looks into.
export const zoneCell = s => s.at.map((v, i) => Math.floor(v + s.normal[i] * 0.5));

// Kitchen items, each a block of bits (16 a side) put on a place zone: a pot with its lid, a kettle, a pan.
const N = 16, idx = (x, y, z) => (y * N + z) * N + x, argb = c => (0xff000000 | c) >>> 0;
export const KITCHEN = { pot: { label: 'Pot' }, kettle: { label: 'Kettle' }, pan: { label: 'Pan' } };
// The backpack's colours, each dark, mid and light (rust bag, its darker back and floor, grey straps and handle, blue
// trim and shoulder straps, yellow buckles), and its parts as boxes of bits from x, to x, y, y, z, z (its front +z).
// Sized to her back: 7 wide, 10 tall, 4 deep (0.44 x 0.62 x 0.25 blocks) in the middle of its cell.
const PACK_COLOURS = { b: [0x8c4424, 0xa65430, 0xbd6a3c], d: [0x6a3218, 0x7a3a1e, 0x884224], g: [0x58585c, 0x6c6c70, 0x808086], u: [0x3b6890, 0x4a7ca8, 0x5b90bc], y: [0xc09630, 0xd8b040, 0xeac858] };
const PACK_BOXES = [
  [6, 10, 0, 8, 7, 8, 'b'], [6, 10, 0, 0, 7, 8, 'd'], [6, 10, 1, 8, 7, 7, 'd'], [7, 9, 9, 9, 8, 8, 'g'],
  [6, 10, 6, 8, 9, 9, 'b'], [6, 10, 6, 6, 9, 9, 'u'], [7, 7, 6, 8, 9, 9, 'g'], [9, 9, 6, 8, 9, 9, 'g'], [7, 7, 6, 6, 9, 9, 'y'], [9, 9, 6, 6, 9, 9, 'y'],
  [6, 10, 1, 4, 9, 9, 'b'], [6, 10, 3, 3, 9, 9, 'g'], [8, 8, 2, 3, 9, 9, 'y'],
  [5, 5, 1, 4, 7, 8, 'b'], [5, 5, 3, 3, 7, 8, 'g'], [5, 5, 2, 2, 8, 8, 'y'], [11, 11, 1, 4, 7, 8, 'b'], [11, 11, 3, 3, 7, 8, 'g'], [11, 11, 2, 2, 8, 8, 'y'],
  [7, 7, 1, 8, 6, 6, 'u'], [9, 9, 1, 8, 6, 6, 'u'],
];
// Which of its three shades a bit takes, mid shade the most.
const packShade = (x, y, z) => { const h = (x * 7 + y * 13 + z * 29 + x * y * 3 + y * z * 5) % 11; return h < 3 ? 0 : h > 8 ? 2 : 1; };
export function itemGrid(name) {
  const g = new Uint32Array(N * N * N), put = (x, y, z, c) => { if (x >= 0 && y >= 0 && z >= 0 && x < N && y < N && z < N) g[idx(x, y, z)] = argb(c); };
  const disc = (cx, cz, r, y, c) => { for (let z = 0; z < N; z++) for (let x = 0; x < N; x++) if (Math.hypot(x - cx, z - cz) <= r) put(x, y, z, c); };
  if (name === 'pot') {
    for (let y = 0; y < 7; y++) disc(7.5, 7.5, 5.6, y, y === 6 ? 0x6a6a74 : 0x4a4a52);
    disc(7.5, 7.5, 5.2, 7, 0x5c5c66); disc(7.5, 7.5, 1.2, 8, 0x8a8a94);
    for (const x of [0, 1, 14, 15]) for (const z of [7, 8]) put(x, 5, z, 0x2a2a2e);
  } else if (name === 'kettle') {
    for (let y = 0; y < 6; y++) disc(7.5, 7.5, 4.6 - (y > 3 ? (y - 3) : 0), y, 0xb4b4bc);
    disc(7.5, 7.5, 1, 6, 0x6a6a72);
    for (let i = 0; i < 4; i++) put(12 + i, 2 + i, 7, 0x9a9aa2), put(12 + i, 2 + i, 8, 0x9a9aa2);
    for (let x = 5; x <= 10; x++) put(x, 8, 7, 0x2a2a2e), put(x, 8, 8, 0x2a2a2e);
    for (const x of [5, 10]) put(x, 7, 7, 0x2a2a2e), put(x, 7, 8, 0x2a2a2e);
  } else if (name === 'pan') {
    disc(7.5, 9.5, 5.6, 0, 0x2c2c30); for (let z = 0; z < N; z++) for (let x = 0; x < N; x++) if (Math.abs(Math.hypot(x - 7.5, z - 9.5) - 5.2) < 0.7) put(x, 1, z, 0x3a3a40);
    for (let z = 0; z < 4; z++) for (const x of [7, 8]) put(x, 1, z, 0x5a3a22);
  } else if (name === 'backpack') {
    for (const [x0, x1, y0, y1, z0, z1, k] of PACK_BOXES) for (let x = x0; x <= x1; x++) for (let y = y0; y <= y1; y++) for (let z = z0; z <= z1; z++) put(x, y, z, PACK_COLOURS[k][packShade(x, y, z)]);
  } else return null;
  return g;
}
// An item's picture: its bits seen from the front, each column's nearest bit, shaded by how far in it is.
export function itemIcon(name) {
  const g = itemGrid(name); if (!g || typeof document === 'undefined') return '';
  const c = document.createElement('canvas'); c.width = c.height = N; const x2 = c.getContext('2d');
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) for (let z = N - 1; z >= 0; z--) {
    const v = g[idx(x, y, z)]; if (!v) continue;
    const k = 0.6 + 0.4 * z / N, r = (v >> 16 & 255) * k, gg = (v >> 8 & 255) * k, b = (v & 255) * k;
    x2.fillStyle = 'rgb(' + (r | 0) + ',' + (gg | 0) + ',' + (b | 0) + ')'; x2.fillRect(x, N - 1 - y, 1, 1); break;
  }
  return c.toDataURL();
}

// The sample: an oven on a stone base, its door a slab of bits in front hinged at its foot (O at the front edge of the
// oven's floor), a place zone on its top taking the kitchen items, a use zone on the door's face (hidden from its
// menu) and a place inside under the cooktop, its item kept in the piece, not drawn.
export function ovenPiece(name = 'Oven') {
  const door = new Uint32Array(N * N * N);
  for (let y = 1; y < 15; y++) for (let x = 1; x < 15; x++) for (let z = 0; z < 2; z++) door[idx(x, y, z)] = argb(y > 11 && y < 13 && x > 3 && x < 12 && z === 1 ? 0xb9c4c8 : 0x6f8188);
  return {
    name, kind: 'Build', size: [1, 2, 2], icon: 'oven', version: 1,
    cells: [[0, 0, 0, 'stone', 0], [0, 1, 0, 'oven', 0]], bits: [[0, 1, 1, 0, Array.from(door)]],
    joints: [{ name: 'door', from: 'body', at: [0.5, 1, 1], cells: [[0, 1, 1]], limits: [[0, 90], [0, 0], [0, 0]] }],
    zones: [{ kind: 'place', name: 'Stove top', cells: [[0, 1, 0]], face: 0, facing: 0, takes: ['pot', 'kettle', 'pan'] }, { kind: 'use', name: 'Door', hidden: true, cells: [[0, 1, 1]], face: 4, facing: 0 },
      { kind: 'place', name: 'Inside', inside: true, cells: [[0, 1, 0]], face: 4, facing: 0 }],
  };
}
// Its two states: the door closed and open flat.
export const OVEN_STATES = [{ name: 'Closed', v: { door: [0, 0, 0] } }, { name: 'Open', v: { door: [90, 0, 0] } }];
// Its two clips, made as the animation maker makes them: the door open (down to flat) and close, once each.
export const OVEN_CLIPS = [
  { name: 'open', kind: 'once', frames: 6, fps: 12, keys: { door: [{ f: 0, v: [0, 0, 0], ease: 'ease in-out' }, { f: 6, v: [90, 0, 0], ease: 'ease in-out' }] } },
  { name: 'close', kind: 'once', frames: 6, fps: 12, keys: { door: [{ f: 0, v: [90, 0, 0], ease: 'ease in-out' }, { f: 6, v: [0, 0, 0], ease: 'ease in-out' }] } },
];

// Named states (Medium 20, 771 A): the samples pictured for them. Each cell of bits drawn from its place in the piece,
// so patterns run on across cells; colour(x, y, z) gives a bit's colour or 0, x and y counted in bits from the piece's
// corner. A piece's states are its kind's saved poses, by name; these are the seeds.
function bitsCell(cx, cy, colour) {
  const g = new Uint32Array(N * N * N);
  for (let y = 0; y < N; y++) for (let z = 0; z < N; z++) for (let x = 0; x < N; x++) { const c = colour(cx * N + x, cy * N + y, z); if (c) g[idx(x, y, z)] = argb(c); }
  return Array.from(g);
}
const hinge = (name, from, at, cells, lim) => ({ name, from, at, cells, kind: 'hinge', axis: 1, limits: [[0, 0], lim, [0, 0]] });
const turnKey = (j, a, b, frames = 8) => ({ [j]: [{ f: 0, v: [0, a, 0], ease: 'ease in-out' }, { f: frames, v: [0, b, 0], ease: 'ease in-out' }] });
const clipOf = (name, keys, frames = 8) => ({ name, kind: 'once', frames, fps: 12, keys });

// Curtains: a brass rod 6 wide over four cloth panels, each 2 tall and 2 bits thick, hinged on Y at its outer edge.
// The inner panels hang from the outer ones, so Half folds them back over the outer, and Open folds both past the frame.
export function curtainsPiece(name = 'Curtains') {
  const cloth = (x, y, z) => { if (z < 7 || z > 8 || y > 30) return 0; const f = (x >> 1) % 3; return y < 2 ? 0x5a1018 : f === 0 ? 0x6e1420 : f === 1 ? 0x8c1e2c : 0xa42a38; };
  const rod = (x, y, z) => (y >= 40 && y <= 42 && z >= 6 && z <= 9 ? ((x < 3 || x > 92) ? 0xe8c060 : 0xc8a040) : y >= 32 && y <= 39 && z === 7 && x % 8 === 3 && x > 15 && x < 80 ? 0xb08a30 : 0);
  const bits = [];
  for (let x = 0; x < 6; x++) bits.push([x, 2, 0, 0, bitsCell(x, 2, rod)]);
  for (let x = 1; x < 5; x++) for (let y = 0; y < 2; y++) bits.push([x, y, 0, 0, bitsCell(x, y, cloth)]);
  const col = x => [[x, 0, 0], [x, 1, 0]];
  return {
    name, kind: 'Build', size: [6, 3, 1], icon: 'curtains', version: 1, cells: [], bits,
    joints: [hinge('L1', 'body', [1, 0, 0.5], col(1), [-180, 180]), hinge('L2', 'L1', [2, 0, 0.5], col(2), [-180, 180]),
      hinge('R1', 'body', [5, 0, 0.5], col(4), [-180, 180]), hinge('R2', 'R1', [4, 0, 0.5], col(3), [-180, 180])],
    zones: [{ kind: 'use', name: 'Curtains', cells: [1, 2, 3, 4].flatMap(col), face: 5, facing: 2, plays: 'Open', then: 'Closed' }],
  };
}
const pose4 = (l1, l2, r1, r2) => ({ L1: [0, l1, 0], L2: [0, l2, 0], R1: [0, r1, 0], R2: [0, r2, 0] });
export const CURTAIN_STATES = [{ name: 'Closed', v: pose4(0, 0, 0, 0) }, { name: 'Half', v: pose4(0, 180, 0, 180) }, { name: 'Open', v: pose4(180, 180, 180, 180) }];

// A door in a stone frame: its leaf a slab of planks 2 cells tall, hinged on Y at its left front corner, opening a
// quarter toward the front (-z); and a panel on a post, its button a Use zone, set beside it.
const plank = (x, y, z) => (z > 2 ? 0 : x % 16 === 0 || x % 16 === 15 || y % 16 === 0 && y > 0 ? 0x6a4424 : (x >> 2) % 2 ? 0x9a6a3c : 0x8a5e34);
export function doorPiece(name = 'Door') {
  const leaf = (x, y, z) => (y > 30 ? 0 : (x - 16 >= 11 && x - 16 <= 13 && y >= 14 && y <= 16 && z <= 4 ? 0xd8b040 : plank(x - 16, y, z)));
  return {
    name, kind: 'Build', size: [3, 3, 1], icon: 'door', version: 1,
    cells: [[0, 0, 0, 'stone', 0], [0, 1, 0, 'stone', 0], [0, 2, 0, 'stone', 0], [1, 2, 0, 'stone', 0], [2, 0, 0, 'stone', 0], [2, 1, 0, 'stone', 0], [2, 2, 0, 'stone', 0]],
    bits: [[1, 0, 0, 0, bitsCell(1, 0, leaf)], [1, 1, 0, 0, bitsCell(1, 1, leaf)]],
    joints: [hinge('door', 'body', [1, 0, 0], [[1, 0, 0], [1, 1, 0]], [0, 90])],
    zones: [{ kind: 'use', name: 'Door', cells: [[1, 0, 0], [1, 1, 0]], face: 5, facing: 2, plays: 'open', then: 'close' }],
  };
}
export const DOOR_CLIPS = [clipOf('open', turnKey('door', 0, 90)), clipOf('close', turnKey('door', 90, 0))];
export function panelPiece(name = 'Panel') {
  const face = (x, y, z) => {
    if (y < 16) return 0;
    const u = x, v = y - 16;
    if (u >= 5 && u <= 10 && v >= 1 && v <= 13) return z >= 2 && z <= 6 ? 0x8a9096 : z <= 1 && u >= 6 && u <= 9 && v >= 7 && v <= 10 ? 0xd83c3c : z === 1 && u >= 7 && u <= 8 && v >= 2 && v <= 5 ? 0x3a3a40 : 0;
    return u >= 6 && u <= 9 && z >= 4 && z <= 9 ? 0x5c6066 : 0;
  };
  return {
    name, kind: 'Build', size: [1, 2, 1], icon: 'panel', version: 1, cells: [[0, 0, 0, 'stone', 0]], bits: [[0, 1, 0, 0, bitsCell(0, 1, face)]],
    joints: [], zones: [{ kind: 'use', name: 'Button', cells: [[0, 1, 0]], face: 5, facing: 2 }],
  };
}

// A vehicle gate in brick posts: two iron leaves 2 wide and 3 tall, each hinged at its outer front corner and opening
// toward the front; inside the left leaf as seen from the front a person-sized door 1 by 2 with a handle, hinged on the
// leaf, so it rides the leaf when the gate swings. Each part has its own Use zone; the posts belong to neither.
export function gatePiece(name = 'Gate') {
  const iron = (x, y, z) => (y > 47 || z > 3 || z < 1 ? 0 : y === 47 || y === 0 || x % 32 === 16 || x % 32 === 17 ? 0x15171a : x % 4 === 0 ? 0x30343a : 0x1e2125);
  const small = (x, y, z) => {
    const u = x - 48;
    if (z === 0) return u >= 2 && u <= 4 && y >= 14 && y <= 15 ? 0xc0c4c8 : 0;
    if (z > 3 || y > 31) return 0;
    return u === 0 || u === 15 || y === 31 || y === 0 ? 0x0c0d0f : u === 3 && y >= 12 && y <= 17 ? 0x9a9ea4 : u % 4 === 0 ? 0x30343a : 0x1e2125;
  };
  const bits = [];
  for (let x = 1; x < 5; x++) for (let y = 0; y < 3; y++) bits.push([x, y, 0, 0, bitsCell(x, y, x === 3 && y < 2 ? small : iron)]);
  const cells = [];
  for (const x of [0, 5]) for (let y = 0; y < 4; y++) cells.push([x, y, 0, 'brick', 0]);
  const leaf = x => [0, 1, 2].flatMap(y => [[x, y, 0], [x + 1, y, 0]]), door = [[3, 0, 0], [3, 1, 0]], left = leaf(3).filter(c => !(c[0] === 3 && c[1] < 2));
  return {
    name, kind: 'Build', size: [6, 4, 1], icon: 'gate', version: 1, cells, bits,
    joints: [hinge('left leaf', 'body', [5, 0, 0], left, [-90, 0]), hinge('right leaf', 'body', [1, 0, 0], leaf(1), [0, 90]), hinge('side door', 'left leaf', [4, 0, 0], door, [-90, 0])],
    zones: [{ kind: 'use', name: 'Gate', cells: left.concat(leaf(1)), face: 5, facing: 2, plays: 'open gate', then: 'close gate' },
      { kind: 'use', name: 'Side door', cells: door, face: 5, facing: 2, plays: 'open door', then: 'close door' }],
  };
}
export const GATE_CLIPS = [
  clipOf('open gate', Object.assign(turnKey('left leaf', 0, -90, 12), turnKey('right leaf', 0, 90, 12)), 12), clipOf('close gate', Object.assign(turnKey('left leaf', -90, 0, 12), turnKey('right leaf', 90, 0, 12)), 12),
  clipOf('open door', turnKey('side door', 0, -90)), clipOf('close door', turnKey('side door', -90, 0)),
];

export const GATE_STATES = [{ name: 'Closed', v: { 'left leaf': [0, 0, 0], 'right leaf': [0, 0, 0] } }, { name: 'Open', v: { 'left leaf': [0, -90, 0], 'right leaf': [0, 90, 0] } }];

// A control console: a stone desk under 6 buttons, 2 rows of 3, read left to right from the front, each a Press zone on
// its cell's front face. One panel face for all; a cap stands proud of it by its sink depth (one bit if it only
// lights). One of each look: sink, light, sink and light, 2 bits deep, and a toggle that lights.
export const CONSOLE_BUTTONS = [
  { name: 'Curtains open', colour: 0x3cb45a, sink: true, depth: 1 }, { name: 'Curtains half', colour: 0xe0b030, light: true }, { name: 'Curtains closed', colour: 0xd04040, sink: true, light: true, depth: 1 },
  { name: 'Door 40', colour: 0x3c78d8, sink: true, depth: 2 }, { name: 'Door closed', colour: 0x8a5ad0, sink: true, light: true, depth: 1 }, { name: 'Gate', colour: 0xe07a28, toggle: true, light: true, sink: true, depth: 1 },
];
export function consolePiece(name = 'Console') {
  const cells = [[0, 0, 0, 'stone', 0], [1, 0, 0, 'stone', 0], [2, 0, 0, 'stone', 0]], bits = [], zones = [];
  const face = Math.max(...CONSOLE_BUTTONS.map(b => (b.sink ? b.depth : 1)));
  CONSOLE_BUTTONS.forEach((b, i) => {
    const x = 2 - (i % 3), y = 2 - Math.floor(i / 3), proud = b.sink ? b.depth : 1;
    bits.push([x, y, 0, 0, bitsCell(0, 0, (u, v, z) => {
      if (z < face) return z >= face - proud && u >= 4 && u <= 11 && v >= 4 && v <= 11 ? (u === 4 || v === 11 ? b.colour + 0x101010 : b.colour) : 0;
      return u === 0 || u === 15 || v === 0 || v === 15 ? 0x2a2d32 : 0x3e434a;
    })]);
    zones.push(Object.assign({ kind: 'use', name: b.name, cells: [[x, y, 0]], face: 5, facing: 2 }, b.sink ? { sink: true, depth: b.depth } : {}, b.light ? { light: true } : {}, b.toggle ? { toggle: true } : {}));
  });
  return { name, kind: 'Build', size: [3, 3, 1], icon: 'console', version: 1, cells, bits, joints: [], zones };
}

// Checks for the self-test, on the sample alone: its skeleton, the door's cells swung open and its way, a pose
// snapped, the stove top's spot and the cell a pot goes in, and a zone on the door moving with it.
export function pieceChecks() {
  const wrong = [], bp = ovenPiece(), spec = pieceSpec(bp, (cells, bits) => cells.concat(bits).map(() => new THREE.Object3D()));
  if (spec.joints.length !== 1 || spec.joints[0].name !== 'door' || spec.joints[0].part.meshes.length !== 1 || spec.root.meshes.length !== 2) wrong.push('the oven as a body with its door on an O * joint');
  const body = makeBody(spec);
  if (!body.joints.has('door') || body.handles.filter(h => h.userData.joint === 'door').length !== 2 || !body.handles.some(h => h.userData.anchor)) wrong.push('the door joint drawn as O * with the anchor');
  const shut = posedCells(bp, {}), open = posedCells(bp, { door: [90, 0, 0] }), d = open.find(c => c.part === 'door');
  if (shut.some(c => !near(c.from, c.to) || c.way)) wrong.push('the cells at rest where they were built');
  if (!d || d.to.join() !== '0,0,1' || !near(TURNS[d.way]([0, 1, 0]), [0, 0, 1]) || open.filter(c => c.part === 'body').some(c => !near(c.from, c.to))) wrong.push('the door swung open: ' + JSON.stringify(d));
  if (compose(d.way, 0) !== d.way || TURNS[compose(1, 1)]([0, 0, 1]).join() !== TURNS[2]([0, 0, 1]).join()) wrong.push('turns put together');
  if (JSON.stringify(snapPose({ door: [65, -10, 140] })) !== '{"door":[90,0,180]}') wrong.push('a pose snapped to quarters');
  const top = zoneSpot(bp, bp.zones[0], {});
  if (top.at.join() !== '0.5,2,0.5' || top.normal.join() !== '0,1,0' || zoneCell(top).join() !== '0,2,0' || top.part !== 'body') wrong.push('the stove top: ' + JSON.stringify(top));
  const was = zoneSpot(bp, bp.zones[1], {}), now = zoneSpot(bp, bp.zones[1], { door: [90, 0, 0] });
  if (was.at.join() !== '0.5,1.5,2' || now.at.join() !== '0.5,0,1.5' || now.normal.join() !== '0,-1,0' || now.part !== 'door') wrong.push('a zone on the door moving with it: ' + JSON.stringify(now));
  for (const k of Object.keys(KITCHEN)) { const g = itemGrid(k); if (!g || !g.some(Boolean)) wrong.push('the ' + k + ' made of bits'); }
  return wrong;
}
