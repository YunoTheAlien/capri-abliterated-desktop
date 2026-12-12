// Part items, each a block of bits (16 a side) like the kitchen items: what breaking gives by matter. Each can be laid
// in the world as bits; its picture is rendered from the bits and, dropped or held, that picture is made thick.
const N = 16, idx = (x, y, z) => (y * N + z) * N + x, argb = c => (0xff000000 | c) >>> 0;
// A steady speckle so each bit of one colour differs a little, the same every time.
const speck = (x, y, z) => ((x * 73856093) ^ (y * 19349663) ^ (z * 83492791)) >>> 0;
function shade(c, x, y, z, by) {
  const k = 1 + ((speck(x, y, z) % 9) - 4) * by;
  return [16, 8, 0].reduce((v, s) => v | Math.max(0, Math.min(255, Math.round((c >> s & 255) * k))) << s, 0);
}
export const PART_ITEMS = { rocks: { label: 'Rocks', asBits: true }, stick: { label: 'Stick', asBits: true }, seeds: { label: 'Seeds', asBits: true }, leaf_litter: { label: 'Leaf litter', asBits: true } };
export function partGrid(name) {
  const g = new Uint32Array(N * N * N), put = (x, y, z, c) => { if (x >= 0 && y >= 0 && z >= 0 && x < N && y < N && z < N) g[idx(x, y, z)] = argb(c); };
  const lump = (cx, cy, cz, rx, ry, rz, c, by) => {
    for (let y = 0; y < N; y++) for (let z = 0; z < N; z++) for (let x = 0; x < N; x++)
      if (((x + 0.5 - cx) / rx) ** 2 + ((y + 0.5 - cy) / ry) ** 2 + ((z + 0.5 - cz) / rz) ** 2 <= 1) put(x, y, z, shade(c, x, y, z, by));
  };
  if (name === 'rocks') {
    lump(5, 2.5, 8.5, 3.8, 2.6, 3.6, 0x8a8a8c, 0.05); lump(11, 2, 6, 3.2, 2.1, 3, 0x76777a, 0.05);
    lump(10, 2, 12, 2.9, 2, 2.8, 0x9a9890, 0.05); lump(7.5, 5, 8, 2.6, 2.1, 2.6, 0x828286, 0.05);
  } else if (name === 'stick') {
    // Half a block long, one bit through, with a knot at each end and a twig off its middle.
    for (let i = 0; i <= 6; i++) for (const ox of [0, 1]) put(5 + i + ox, 1 + i, 8, shade(i < 1 || i > 5 ? 0x5e3d22 : 0x7a5230, i, ox, 8, 0.06));
    for (let i = 1; i <= 2; i++) put(8 - i, 4 + i, 8, shade(0x6b4628, i, 0, 8, 0.06));
  } else if (name === 'seeds') {
    const grains = [[4, 0, 5], [8, 0, 4], [11, 0, 7], [5, 0, 10], [9, 0, 11], [7, 0, 7], [6, 2, 6], [9, 2, 8], [7, 2, 9], [8, 4, 7]];
    grains.forEach(([x, y, z], i) => { const c = i % 3 ? 0xd8b86a : 0xb98d42; for (let dx = 0; dx < 3; dx++) for (let dy = 0; dy < 2; dy++) for (let dz = 0; dz < 2; dz++) put(x + dx, y + dy, z + dz, shade(c, x + dx, y + dy, z + dz, 0.04)); });
  } else if (name === 'leaf_litter') {
    // Fallen leaves, each an oval one bit thick turned its own way, a few lying on others.
    const fallen = [[5, 0, 6, 0.5, 0x8a6a2e], [9.5, 0, 5, -0.6, 0x6f7a2c], [11, 0, 9.5, 1.2, 0xa0582a], [6.5, 0, 10.5, -1.1, 0x5f5a26], [8.5, 1, 8, 0.2, 0x9a7434], [4.5, 1, 9, 1.4, 0x7d4a24]];
    for (const [cx, y, cz, a, c] of fallen) for (let z = 0; z < N; z++) for (let x = 0; x < N; x++) {
      const dx = x + 0.5 - cx, dz = z + 0.5 - cz, u = dx * Math.cos(a) + dz * Math.sin(a), v = dz * Math.cos(a) - dx * Math.sin(a);
      if ((u / 2.6) ** 2 + (v / 1.3) ** 2 <= 1) put(x, y, z, shade(c, x, y, z, 0.06));
    }
  } else return null;
  return g;
}

// A picture's colours are screen colours; a mesh's are the renderer's own linear ones, so each is turned back, or the
// drop draws lighter than the bits it came from.
const linear = c => (c <= 0.04045 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4));

// A picture made thick, the way block games make held items from flat pictures: each solid pixel a thin box, its
// front and back the pixel's colour, its sides only where the next pixel is clear. Positions, normals and colours to
// build a mesh from, size wide and depth deep, centred.
export function thickPicture(px, w, h, size, depth) {
  const pos = [], nor = [], col = [], s = size / Math.max(w, h), solid = (x, y) => x >= 0 && y >= 0 && x < w && y < h && px[(y * w + x) * 4 + 3] > 127;
  const quad = (a, b, c, d, n, rgb) => { for (const p of [a, b, c, a, c, d]) { pos.push(...p); nor.push(...n); col.push(...rgb); } };
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    if (!solid(x, y)) continue;
    const i = (y * w + x) * 4, rgb = [linear(px[i] / 255), linear(px[i + 1] / 255), linear(px[i + 2] / 255)];
    const x0 = (x - w / 2) * s, x1 = x0 + s, y1 = (h / 2 - y) * s, y0 = y1 - s, f = depth / 2, b = -depth / 2;
    quad([x0, y0, f], [x1, y0, f], [x1, y1, f], [x0, y1, f], [0, 0, 1], rgb);
    quad([x1, y0, b], [x0, y0, b], [x0, y1, b], [x1, y1, b], [0, 0, -1], rgb);
    const edge = rgb.map(v => v * 0.8);
    if (!solid(x - 1, y)) quad([x0, y0, b], [x0, y0, f], [x0, y1, f], [x0, y1, b], [-1, 0, 0], edge);
    if (!solid(x + 1, y)) quad([x1, y0, f], [x1, y0, b], [x1, y1, b], [x1, y1, f], [1, 0, 0], edge);
    if (!solid(x, y - 1)) quad([x0, y1, f], [x1, y1, f], [x1, y1, b], [x0, y1, b], [0, 1, 0], edge);
    if (!solid(x, y + 1)) quad([x0, y0, b], [x1, y0, b], [x1, y0, f], [x0, y0, f], [0, -1, 0], edge);
  }
  return { pos, nor, col };
}

// For the self-test: each part has bits; a picture made thick keeps its solid pixels and closes its edges.
export function partChecks() {
  const wrong = [];
  for (const name of Object.keys(PART_ITEMS)) { const g = partGrid(name); if (!g || !g.some(v => v)) wrong.push(name + ' has no bits'); }
  const px = new Uint8ClampedArray(3 * 2 * 4);
  for (const [x, y] of [[0, 0], [1, 0], [1, 1]]) px[(y * 3 + x) * 4 + 3] = 255;
  const t = thickPicture(px, 3, 2, 3, 0.5), quads = t.pos.length / 18;
  if (quads !== 3 * 2 + 8) wrong.push('a thick L of three pixels has ' + quads + ' faces, not 14');
  px[0] = 188; const mid = thickPicture(px, 3, 2, 3, 0.5).col[0];
  if (Math.abs(mid - 0.5) > 0.01) wrong.push('a thick picture keeps screen colours, ' + mid.toFixed(3) + ' for 188');
  return wrong;
}
