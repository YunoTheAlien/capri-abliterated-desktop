// Worn things: each a block of bits (16 a side, as kitchen items) worn on a body's
// attachment points. A thing names the points it goes on, the first the body has; a pair goes on both of its points.
// Its fit per body kind, the maker's, places it there; the wearer's offset goes over that.
import { itemGrid } from './pieces.js';
import { STOCK_CLIPS } from './figure.js';

const N = 16, idx = (x, y, z) => (y * N + z) * N + x, argb = c => (0xff000000 | c) >>> 0;
// A grid drawn from boxes of bits, from x, to x, y, y, z, z, each a colour.
function boxes(list) {
  const g = new Uint32Array(N * N * N);
  for (const [x0, x1, y0, y1, z0, z1, c] of list) for (let x = x0; x <= x1; x++) for (let y = y0; y <= y1; y++) for (let z = z0; z <= z1; z++) g[idx(x, y, z)] = argb(c);
  return g;
}
const GRIDS = {
  // A cap: its crown, a darker band, a flat top and a peak to the front (+z).
  hat: () => boxes([[4, 11, 0, 3, 4, 11, 0x2f8f8a], [4, 11, 0, 0, 4, 11, 0x1f6662], [5, 10, 4, 4, 5, 10, 0x3aa39d], [5, 10, 0, 0, 12, 14, 0x1f6662]]),
  // One boot, worn on each foot: a shaft round the ankle, the foot to the front, a dark sole.
  boots: () => boxes([[6, 9, 2, 5, 5, 8, 0x6b4a2e], [6, 9, 0, 1, 5, 10, 0x6b4a2e], [6, 9, 0, 0, 5, 10, 0x2e241c], [6, 9, 5, 5, 5, 8, 0x8a6240]]),
  // A bow: a knot between two loops, two short tails below.
  ribbon: () => boxes([[3, 12, 2, 2, 7, 8, 0xe0325a], [3, 12, 4, 4, 7, 8, 0xe0325a], [3, 3, 3, 3, 7, 8, 0xe0325a], [12, 12, 3, 3, 7, 8, 0xe0325a],
    [7, 8, 2, 4, 7, 8, 0xb0204a], [6, 6, 0, 1, 7, 8, 0xe0325a], [9, 9, 0, 1, 7, 8, 0xe0325a]]),
  // The fox's pack: a strap over its back, a pouch with a flap and buckle on each side, a rolled blanket on top.
  foxpack: () => boxes([[0, 15, 10, 10, 7, 8, 0x4a3626], [0, 1, 4, 9, 5, 10, 0xb07a3c], [14, 15, 4, 9, 5, 10, 0xb07a3c],
    [0, 1, 8, 9, 5, 10, 0x8a5a2a], [14, 15, 8, 9, 5, 10, 0x8a5a2a], [0, 0, 7, 7, 7, 8, 0xd8b040], [15, 15, 7, 7, 7, 8, 0xd8b040],
    [3, 12, 11, 12, 6, 9, 0x4a7ca8], [5, 5, 11, 12, 6, 9, 0x6c6c70], [10, 10, 11, 12, 6, 9, 0x6c6c70]]),
};
// fit: by body kind (any for the rest), the grid's middle placed from the point (blocks) and turned (degrees);
// slot: the kind of WEARING slot it goes in; carries: the cells a pack adds to Packs while worn.
export const WEARABLES = {
  hat: { label: 'Hat', slot: 'Head', on: ['head_'], fit: { any: { at: [0, 0.38, 0] } } },
  boots: { label: 'Boots', slot: 'Feet', on: [['foot_left_', 'foot_right_']], fit: { any: { at: [0, 0.46, 0] } } },
  backpack: { label: 'Backpack', slot: 'Back', carries: 18, on: ['back_'], fit: { any: { at: [0.03, 0.19, -0.105], turn: [0, 180, 0] } } },
  ribbon: { label: 'Ribbon', slot: 'Head', on: ['head_', 'tail_'], fit: { any: { at: [0, 0.47, -0.1] }, fox: { at: [0, 0.47, 0] } } },
  foxpack: { label: 'Fox pack', slot: 'Back', on: ['back_'], fit: { any: { at: [0, -0.125, 0] } } },
};
export const wearGrid = name => (name === 'backpack' ? itemGrid('backpack') : GRIDS[name] ? GRIDS[name]() : null);
// The points a thing goes on for a body with these point names: the first it fits whole, else none.
export function wearPoints(name, has) {
  const w = WEARABLES[name]; if (!w) return null;
  for (const o of w.on) { const all = [].concat(o); if (all.every(p => has.includes(p))) return all; }
  return null;
}
export function wearFit(name, kind) { const f = (WEARABLES[name] || {}).fit || {}; const v = f[kind] || f.any || {}; return { at: (v.at || [0, 0, 0]).slice(), turn: (v.turn || [0, 0, 0]).slice() }; }

// The poses a fit holds her in, still: a T pose, or where the stock sit, lie and aim end.
export const FIT_POSES = ['T pose', 'sit', 'lie', 'aim'];
export function fitPose(name) {
  if (name === 'T pose') return { leftShoulder: [0, 0, 90], rightShoulder: [0, 0, -90] };
  const c = (STOCK_CLIPS.body || []).find(k => k.name === name); if (!c) return null;
  const out = {};
  for (const [j, keys] of Object.entries(c.keys)) out[j] = keys[keys.length - 1].v.slice();
  return out;
}

// A worn thing's picture: its bits seen from the front, nearer ones lighter, as the kitchen items are drawn.
export function wearIcon(name) {
  const g = wearGrid(name); if (!g || typeof document === 'undefined') return '';
  const c = document.createElement('canvas'); c.width = c.height = N; const x2 = c.getContext('2d');
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) for (let z = N - 1; z >= 0; z--) {
    const v = g[idx(x, y, z)]; if (!v) continue;
    const k = 0.6 + 0.4 * z / N; x2.fillStyle = 'rgb(' + ((v >> 16 & 255) * k | 0) + ',' + ((v >> 8 & 255) * k | 0) + ',' + ((v & 255) * k | 0) + ')'; x2.fillRect(x, N - 1 - y, 1, 1); break;
  }
  return c.toDataURL();
}
// The slots of the WEARING window as data (1915): where each sits, how many, its outline and the kind it takes.
export const SLOTS = [
  { name: 'Head', side: 'left', count: 1, icon: 'head', takes: 'Head' }, { name: 'Body', side: 'left', count: 1, icon: 'body', takes: 'Body' },
  { name: 'Hands', side: 'left', count: 1, icon: 'hands', takes: 'Hands' }, { name: 'Legs', side: 'left', count: 1, icon: 'legs', takes: 'Legs' },
  { name: 'Feet', side: 'left', count: 1, icon: 'feet', takes: 'Feet' }, { name: 'Main hand', side: 'left', count: 1, icon: 'main', takes: 'Main hand' },
  { name: 'Neck', side: 'right', count: 1, icon: 'neck', takes: 'Neck' }, { name: 'Ring', side: 'right', count: 2, icon: 'ring', takes: 'Ring' },
  { name: 'Back', side: 'right', count: 1, icon: 'back', takes: 'Back' }, { name: 'Off hand', side: 'right', count: 1, icon: 'off', takes: 'Off hand' },
  { name: 'Belt', side: 'extras', count: 1, icon: 'belt', takes: 'Belt' }, { name: 'Charm', side: 'extras', count: 3, icon: 'charm', takes: 'Charm' },
  { name: 'Ring', side: 'extras', count: 2, icon: 'ring', takes: 'Ring' },
];
// Each slot one by one, keyed by its side, name and place among its kind there.
export const slotList = () => SLOTS.flatMap(s => Array.from({ length: s.count }, (_, i) => ({ key: s.side + ':' + s.name + ':' + i, name: s.name, side: s.side, icon: s.icon, takes: s.takes })));
// Faint outlines for empty slots, 24 px, drawn in the slot's own colour.
export const SLOT_ICONS = {
  head: 'M5 16h14M7 16c0-4 2-7 5-7s5 3 5 7', body: 'M8 5l-4 3 2 3 2-1v9h8v-9l2 1 2-3-4-3c-1 2-2 2-4 2s-3 0-4-2z',
  hands: 'M8 20v-7l-2-3 1-1 3 2V6h2v5h1V5h2v6h1V7h2v8c0 3-2 5-5 5z', legs: 'M7 4h10l1 16h-4l-2-10-2 10H6z',
  feet: 'M8 4h4v9h5c2 0 3 2 3 4v2H8z', main: 'M6 19l8-8M11 6c3-1 6 0 7 2-2-1-4-1-6 0z',
  neck: 'M6 4c0 6 3 9 6 9s6-3 6-9M12 13v2', ring: 'M12 9a5 5 0 1 0 0.01 0M10 7l2-2 2 2', back: 'M8 8h8v11H8zM10 8V6h4v2M8 12h8',
  off: 'M6 5h12v6c0 4-3 7-6 8-3-1-6-4-6-8z', belt: 'M3 10h18v4H3zM10 9h4v6h-4z', charm: 'M12 4l5 8-5 8-5-8zM12 9l2 3-2 3-2-3z',
};
