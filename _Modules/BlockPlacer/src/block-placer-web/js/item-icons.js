// Inventory art made from small cuboids. The same transparent render is used by the hotbar, Storage, stations and
// held-item card, so a tool never changes silhouette between screens.
const PALETTES = {
  wood: ['#5b321b', '#8b532b', '#b8793d'], iron: ['#59636a', '#929da3', '#c9d1d4'],
  gold: ['#8a5b12', '#d49a25', '#f1c750'], cord: ['#33291f', '#655342', '#9b8268'],
};

function tint(hex, by) {
  const n = parseInt(hex.slice(1), 16), part = s => Math.max(0, Math.min(255, Math.round(((n >> s) & 255) * by)));
  return 'rgb(' + part(16) + ',' + part(8) + ',' + part(0) + ')';
}
const project = (p, k) => [(p[0] - p[2]) * k, (-p[1] + (p[0] + p[2]) * 0.48) * k];

function cuboidFaces(box, k) {
  const [x, y, z, w, h, d, colour] = box, p = (a, b, c) => project([x + a, y + b, z + c], k);
  return [
    { c: tint(colour, 1.14), p: [p(0, h, 0), p(w, h, 0), p(w, h, d), p(0, h, d)] },
    { c: tint(colour, 0.78), p: [p(0, 0, d), p(0, h, d), p(w, h, d), p(w, 0, d)] },
    { c: tint(colour, 0.94), p: [p(w, 0, 0), p(w, h, 0), p(w, h, d), p(w, 0, d)] },
  ];
}

function render(boxes) {
  const size = 96, logical = boxes.flatMap(b => cuboidFaces(b, 1).flatMap(f => f.p));
  const lo = [Math.min(...logical.map(p => p[0])), Math.min(...logical.map(p => p[1]))], hi = [Math.max(...logical.map(p => p[0])), Math.max(...logical.map(p => p[1]))];
  const k = Math.min(76 / Math.max(1, hi[0] - lo[0]), 76 / Math.max(1, hi[1] - lo[1]));
  const ox = (size - (hi[0] - lo[0]) * k) / 2 - lo[0] * k, oy = (size - (hi[1] - lo[1]) * k) / 2 - lo[1] * k;
  const c = document.createElement('canvas'); c.width = c.height = size; const g = c.getContext('2d');
  const ordered = boxes.slice().sort((a, b) => (a[0] + a[2] + a[1] * 0.08) - (b[0] + b[2] + b[1] * 0.08));
  for (const box of ordered) for (const face of cuboidFaces(box, k)) {
    g.beginPath(); face.p.forEach((p, i) => { const x = p[0] + ox, y = p[1] + oy; if (i) g.lineTo(x, y); else g.moveTo(x, y); }); g.closePath();
    g.fillStyle = face.c; g.fill(); g.strokeStyle = 'rgba(18,14,11,.55)'; g.lineWidth = Math.max(0.75, k * 0.06); g.stroke();
  }
  return c.toDataURL('image/png');
}

const box = (x, y, z, w, h, d, c) => [x, y, z, w, h, d, c];
function handle(n = 7, colour = PALETTES.wood[1]) {
  const out = []; for (let i = 0; i < n; i++) out.push(box(i * 0.72, i * 0.78, 0, 1.05, 1.05, 1.05, colour)); return out;
}

const SHAPES = {
  pickaxe() {
    const b = handle(7); for (let i = 0; i < 7; i++) b.push(box(4.2 + i, 5.9, 0, 1.05, 1.35, 1.35, i === 0 || i === 6 ? PALETTES.iron[0] : PALETTES.iron[1]));
    b.push(box(3.4, 5.3, 0, 1.3, 1.6, 1.35, PALETTES.iron[2])); return b;
  },
  axe() {
    const b = handle(7); b.push(box(4.2, 5.5, 0, 2.1, 2.8, 1.5, PALETTES.iron[1]), box(5.6, 5.1, 0, 2.1, 3.7, 1.5, PALETTES.iron[2]), box(7.1, 5.5, 0, 1.1, 2.7, 1.5, PALETTES.iron[0])); return b;
  },
  shovel() {
    const b = handle(7); b.push(box(4.8, 6.0, 0, 2.3, 3.1, 1.4, PALETTES.iron[1]), box(5.35, 8.5, 0, 1.2, 1.1, 1.4, PALETTES.iron[2])); return b;
  },
  wand() {
    const b = handle(7, PALETTES.wood[0]); b.push(box(4.4, 5.8, 0, 2.4, 2.2, 1.8, PALETTES.gold[1]), box(5.0, 7.6, 0.2, 1.2, 1.2, 1.4, PALETTES.gold[2])); return b;
  },
  rod() {
    const b = handle(9, PALETTES.wood[2]);
    b.push(box(6.1, 7.4, 0, 1.0, 1.0, 1.0, PALETTES.iron[2]), box(7.0, 8.0, 0, 1.0, 1.0, 1.0, PALETTES.iron[1]));
    for (let i = 0; i < 5; i++) b.push(box(7.8 + i * 0.55, 8.4 - i * 0.35, 0.2, 0.42, 0.42, 0.42, PALETTES.cord[2]));
    b.push(box(10.0, 6.7, 0.1, 0.8, 1.2, 0.7, PALETTES.iron[2])); return b;
  },
};

const cache = new Map();
export function toolIcon(name) {
  if (cache.has(name)) return cache.get(name);
  const make = SHAPES[name]; if (!make || typeof document === 'undefined') return '';
  const icon = render(make()); cache.set(name, icon); return icon;
}
