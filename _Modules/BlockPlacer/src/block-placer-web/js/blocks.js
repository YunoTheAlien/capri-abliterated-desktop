// Her blocks and their faces. Until SkinMaker's seamless textures are laid in, each face is drawn here from a seed:
// small, tiling, made on this PC, no picture model. A block's faces: top, side and bottom.
export const STOCK = [
  { name: 'air' },
  { name: 'grass', label: 'Grass', folder: 'Natural', top: ['#4d6b2a', '#5a7a30', '#44602a'], side: ['#7a5a3a', '#6b4e33'], sideTop: '#4d6b2a', bottom: ['#7a5a3a', '#6b4e33'] },
  { name: 'dirt', label: 'Dirt', folder: 'Natural', all: ['#7a5a3a', '#6b4e33', '#83603e'] },
  { name: 'stone', label: 'Stone', folder: 'Natural', all: ['#77736c', '#6a665f', '#827d75'] },
  { name: 'sand', label: 'Sand', folder: 'Natural', all: ['#c9a86a', '#d4b47a', '#bf9d60'] },
  { name: 'snow', label: 'Snow', folder: 'Natural', all: ['#e6edf0', '#dfe7ea', '#f0f4f6'] },
  { name: 'water', label: 'Water', folder: 'Water', liquid: true, all: ['#2f8aa0', '#3796ad', '#2a7f94'], alpha: 0.78 },
  { name: 'planks', label: 'Planks', folder: 'Building', planks: ['#8a5a2b', '#7d5126', '#6b4423'] },
  { name: 'cobble', label: 'Cobblestone', folder: 'Building', cobble: ['#5d5a55', '#6e6a63', '#4c4945'] },
  { name: 'flagstone', label: 'Flagstone', folder: 'Building', flag: ['#77736c', '#8a857d', '#5f5b55'] },
  { name: 'brick', label: 'Brick', folder: 'Building', brick: ['#8e3b2f', '#a14535', '#d8cfc4'] },
  { name: 'glass', label: 'Glass', folder: 'Building', all: ['#bfe7f0', '#cfeef5'], alpha: 0.35 },
  { name: 'leaves', label: 'Leaves', folder: 'Natural', cutout: true, all: ['#3e6b2a', '#4a7a30', '#355a24'] },
  { name: 'log', label: 'Log', folder: 'Natural', top: ['#a57a4a', '#8a5a2b'], side: ['#5a3e22', '#6b4a2a'], bottom: ['#a57a4a', '#8a5a2b'] },
  // Where a floor of a house is, for Neoni's view of it (658 D): placed like a seat, walked through, never drawn in her house.
  { name: 'level', label: 'Level marker', folder: 'Building', marker: true, all: ['#e5a93a', '#c9902e'], alpha: 0.5 }
];

// Blocks drawn here that came after the pack's, so every block before them keeps its number: a log with its bark off.
export const LATER = [
  { name: 'log_stripped', label: 'Stripped log', folder: 'Natural', rings: true, top: ['#c79a62', '#b5864f', '#9c6f3e'], side: ['#c49660', '#b38550', '#a37645'], bottom: ['#c79a62', '#b5864f', '#9c6f3e'] },
  // A planted tree's first stage (trees.js), crossed like the other plants until its cell becomes a log.
  { name: 'sapling', label: 'Sapling', folder: 'Natural', plant: true, sprout: ['#5a3e22', '#4a7a30', '#3e6b2a'] },
  { name:'vine', label:'Vine', folder:'Natural', plant:true, clippable:true, all:['#486a22','#85a73f'] }
];

// A face is 64 x 64 pixels: the block is 16 bits across, so each bit shows 4 x 4 of its picture.
export const SIZE = 64;
const BIT = SIZE / 16;

function rand(seed) { let s = seed || 1; return () => { s = (s * 16807) % 2147483647; return s / 2147483647; }; }
function hash(name) { let h = 7; for (const c of name) h = (h * 31 + c.charCodeAt(0)) % 2147483647; return h || 1; }

function shade(hex, by) {
  const n = parseInt(hex.slice(1), 16), f = v => Math.max(0, Math.min(255, Math.round(v * by)));
  return 'rgb(' + f(n >> 16 & 255) + ',' + f(n >> 8 & 255) + ',' + f(n & 255) + ')';
}

// One 64x64 face, drawn so its edges meet themselves when tiled: the pattern laid out on the 16 bit grid, then fine
// grain and light inside each bit so it reads as a surface rather than flat squares.
function face(kind, colours, seed, sideTop) {
  const c = document.createElement('canvas'); c.width = c.height = SIZE;
  const g = c.getContext('2d'), r = rand(seed), pick = [];
  for (let i = 0; i < 256; i++) pick.push(Math.floor(r() * colours.length));
  if (kind === 'sprout') {
    for (let y = 0; y < SIZE; y++) for (let x = 0; x < SIZE; x++) {
      const fx = x / BIT, fy = y / BIT, stem = Math.abs(fx - 8) < 0.9 && fy > 6;
      const leaf = Math.hypot(fx - 5.5, fy - 7) < 2.6 || Math.hypot(fx - 10.5, fy - 5) < 2.6 || Math.hypot(fx - 8, fy - 3.2) < 2;
      if (!stem && !leaf) continue;
      g.fillStyle = shade(stem && !leaf ? colours[0] : colours[1 + (Math.floor(fx) + Math.floor(fy)) % 2], 0.9 + r() * 0.2); g.fillRect(x, y, 1, 1);
    }
    return c;
  }
  for (let y = 0; y < SIZE; y++) for (let x = 0; x < SIZE; x++) {
    const bx = Math.floor(x / BIT), by = Math.floor(y / BIT), fx = x / BIT, fy = y / BIT;
    let col = colours[pick[by * 16 + bx]];
    if (kind === 'planks') col = (fy % 4 < 0.3) ? colours[2] : (Math.abs(fx - ((by >> 2) * 5) % 16) < 0.3 ? colours[2] : colours[pick[by * 16 + bx] % 2 === 0 || r() < 0.6 ? 0 : 1]);
    if (kind === 'cobble') { const cx = (fx + (by >> 2) * 3) % 5, cy = fy % 4; col = (cx < 0.35 || cy < 0.35) ? colours[2] : colours[pick[by * 16 + bx] % 2]; }
    if (kind === 'flag') { col = (fx % 8 < 0.35 || fy % 8 < 0.35) ? colours[2] : colours[pick[by * 16 + bx] % 2]; }
    if (kind === 'grain') col = (fx + (pick[bx] % 3)) % 5 < 0.45 ? colours[2] : colours[pick[by * 16 + bx] % 2];
    if (kind === 'rings') { const d = Math.hypot(fx - 8, fy - 8); col = d > 7.2 ? colours[2] : Math.floor(d * 0.8) % 2 ? colours[1] : colours[0]; }
    if (kind === 'brick') { const off = ((by >> 2) % 2) * 4; col = (fy % 4 > 3.6 || (fx + off) % 8 > 7.6) ? colours[2] : colours[pick[by * 16 + bx] % 2]; }
    if (sideTop && by < 3 + ((bx * 7) % 3 === 0 ? 1 : 0)) col = sideTop;
    const grain = 0.9 + r() * 0.2, lit = 1.06 - ((x % BIT) + (y % BIT)) * 0.012;
    g.fillStyle = shade(col, grain * lit); g.fillRect(x, y, 1, 1);
  }
  return c;
}

// Draw the same faces the world uses, including crossed foliage and horizontal tracks.
export function blockIcon(b) {
  if (!b || !b.faces) return '';

  const c = document.createElement('canvas'); c.width = c.height = 96; const g = c.getContext('2d');
  const paint = (im, a, d, e, f, x, y, shadeBy) => {
    g.save(); g.setTransform(a / SIZE, d / SIZE, e / SIZE, f / SIZE, x, y); g.drawImage(im, 0, 0, SIZE, SIZE);
    if (shadeBy) { g.fillStyle = 'rgba(0,0,0,' + shadeBy + ')'; g.fillRect(0, 0, SIZE, SIZE); }
    g.restore();
  };
  const side = b.faces.side || b.faces.front || b.faces.top, front = b.faces.front || side, top = b.faces.top || side;
  if (b.plant) {
    if (b.flat) paint(top,43,22,43,-22,5,48,0);
    else {
      // Far halves first so the stems meet in the middle and transparent corners stay open.
      for (const near of [false,true]) for (const [dx,dy] of [[68,19],[-43,30]]) {
        g.save();
        g.setTransform(dx/SIZE,dy/SIZE,0,61/SIZE,48-dx/2,18-dy/2);
        const u=near?SIZE/2:0;
        g.drawImage(front,u,0,SIZE/2,SIZE,u,0,SIZE/2,SIZE);
        g.restore();
      }
    }
    return c.toDataURL('image/png');
  }
  paint(side, 39, 19, 0, 42, 9, 31, 0.3);
  paint(front, 39, -19, 0, 42, 48, 50, 0.12);
  paint(top, 39, 19, 39, -19, 9, 31, 0);
  g.lineJoin = 'round'; g.lineWidth = 1.5; g.strokeStyle = 'rgba(19,14,10,.72)';
  for (const p of [[[9,31],[48,50],[87,31],[48,12]], [[9,31],[48,50],[48,92],[9,73]], [[48,50],[87,31],[87,73],[48,92]]]) {
    g.beginPath(); p.forEach(([x,y], i) => i ? g.lineTo(x,y) : g.moveTo(x,y)); g.closePath(); g.stroke();
  }
  g.strokeStyle = 'rgba(255,244,220,.18)'; g.lineWidth = 1; g.beginPath(); g.moveTo(10,30); g.lineTo(48,12.5); g.lineTo(86,30); g.stroke();
  return c.toDataURL('image/png');
}

import { MORE } from './kenney.js';

export function buildBlocks(extra) {
  const more = MORE.map(([name, label, folder, files, flags]) => Object.assign({ name, label, folder, files, all: ['#77736c', '#6a665f'] }, flags || {}));
  const list = STOCK.concat(more, LATER, extra || []).map((b, id) => Object.assign({ id }, b));
  const byName = {};
  for (const b of list) {
    byName[b.name] = b;
    if (b.name === 'air') continue;
    const seed = hash(b.name);
    const kind = b.sprout ? 'sprout' : b.planks ? 'planks' : b.cobble ? 'cobble' : b.flag ? 'flag' : b.brick ? 'brick' : 'plain';
    const all = b.all || b.planks || b.cobble || b.flag || b.brick || b.sprout;
    b.faces = b.painted || {
      top: face(b.rings ? 'rings' : kind, b.top || all, seed),
      side: face(b.rings ? 'grain' : kind, b.side || all, seed + 1, b.sideTop),
      bottom: face(b.rings ? 'rings' : kind, b.bottom || all, seed + 2)
    };
    b.icon = blockIcon(b);
  }
  return { list, byName };
}
